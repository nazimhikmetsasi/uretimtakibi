using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed partial class ShiftSchedulingService(IShiftSchedulingRepository repository, TimeProvider clock)
{
    public const int MaximumShiftMinutes = 1440;
    public const int MaximumTemplateNameLength = 60;
    public static TimeZoneInfo TimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    public async Task<ShiftSchedule> GetAsync(Guid? lineId, DateOnly? day, ProductionActor actor, CancellationToken token)
    {
        var now = clock.GetUtcNow();
        var date = day ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZone).DateTime);
        var start = LocalStart(date, TimeOnly.MinValue);
        var lines = await repository.ListLinesAsync(token);
        var line = lineId is null ? lines.FirstOrDefault() : lines.SingleOrDefault(item => item.Id == lineId);
        if (line is null)
        {
            if (lineId is not null) throw new ProductionRuleException(ProductionError.NotFound, "Üretim hattı bulunamadı.");
            return new(null, lines, date, false, now, [], [], []);
        }

        var canPlan = actor.IsSupervisor && await repository.IsLineSupervisorAsync(line.Id, actor.Id, token);
        var shifts = await repository.ListShiftsAsync(line.Id, start, start.AddDays(1), token);
        var templates = await repository.ListTemplatesAsync(line.Id, token);
        var downtimes = await repository.ListDowntimesAsync(line.Id, start, start.AddDays(1), token);
        return new(line, lines, date, canPlan, now,
            templates.Select(template => new TemplateDetails(template.Id, template.Name, template.StartsAtLocal,
                template.DurationMinutes, DescribeBreaks(template.Breaks))).ToArray(),
            shifts.Select(shift => new ScheduledShift(shift.Id, shift.Code, shift.ClosedAt, IsAssigned(shift, actor),
                shift.Plans.OrderByDescending(plan => plan.Version).Select(DescribePlan).ToArray()))
                .OrderBy(shift => shift.Plans.FirstOrDefault()?.StartsAt).ThenBy(shift => shift.Code).ToArray(),
            downtimes.Select(item => new DowntimeDetails(item.Id, item.StartedAt, item.EndedAt,
                (item.EndedAt ?? now) - item.StartedAt, item.Cause, item.Detail, item.EntryReason)).ToArray());
    }

    public Task<Guid> CreateTemplateAsync(Guid lineId, string name, TimeOnly startsAtLocal, int durationMinutes,
        IReadOnlyList<BreakMinutes> breaks, ProductionActor actor, CancellationToken token = default)
    {
        name = name.Trim();
        if (name.Length is 0 or > MaximumTemplateNameLength)
            throw new ProductionRuleException(ProductionError.InvalidReason, $"Şablon adı 1–{MaximumTemplateNameLength} karakter olmalı.");
        var plannedBreaks = ValidateBreaks(breaks, durationMinutes);
        return repository.ChangeAsync(lineId, async ct =>
        {
            await RequireLineSupervisor(lineId, actor, ct);
            var templates = await repository.ListTemplatesAsync(lineId, ct);
            if (templates.Any(template => string.Equals(template.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw Conflict("Bu hatta aynı adlı bir şablon var.");

            var template = new ShiftTemplate
            {
                Id = Guid.NewGuid(),
                LineId = lineId,
                Name = name,
                StartsAtLocal = startsAtLocal,
                DurationMinutes = durationMinutes
            };
            template.Breaks.AddRange(plannedBreaks);
            repository.Add(template);
            return template.Id;
        }, token);
    }

    public Task<Guid> OpenAsync(Guid lineId, Guid templateId, DateOnly date, Guid? existingShiftId,
        ProductionActor actor, CancellationToken token = default)
        => repository.ChangeAsync(lineId, async ct =>
        {
            await RequireLineSupervisor(lineId, actor, ct);
            var templates = await repository.ListTemplatesAsync(lineId, ct);
            var template = templates.SingleOrDefault(item => item.Id == templateId)
                ?? throw new ProductionRuleException(ProductionError.NotFound, "Vardiya şablonu bulunamadı.");
            var start = LocalStart(date, template.StartsAtLocal);
            var end = start.AddMinutes(template.DurationMinutes);

            Shift shift;
            if (existingShiftId is { } shiftId)
            {
                shift = await GetAssignedShift(lineId, shiftId, actor, ct);
                if (shift.Plans.Count > 0)
                    throw Conflict("Bu vardiya zaten planlandı. Değişiklik için plan düzeltmesini kullan.");
            }
            else
            {
                shift = new Shift { Id = Guid.NewGuid(), LineId = lineId, Code = $"V-{date:yyyyMMdd}-{template.StartsAtLocal:HHmm}" };
                shift.Supervisors.Add(new ShiftSupervisor { ShiftId = shift.Id, UserId = actor.Id });
            }

            await EnsureNoPlanOverlap(lineId, existingShiftId, start, end, ct);
            shift.TemplateId = template.Id;
            AppendPlan(shift, 1, start, end, ValidateBreaks(DescribeBreaks(template.Breaks), template.DurationMinutes), actor.Id, null);
            if (existingShiftId is null) repository.Add(shift);
            return shift.Id;
        }, token);

    public Task<Guid> ReviseAsync(Guid lineId, Guid shiftId, int expectedVersion, DateTimeOffset start, DateTimeOffset end,
        IReadOnlyList<BreakMinutes> breaks, string reason, ProductionActor actor, CancellationToken token = default)
    {
        reason = ProductionService.RequireReason(reason);
        var plannedBreaks = ValidateBreaks(breaks, (end - start).TotalMinutes);
        return repository.ChangeAsync(lineId, async ct =>
        {
            var shift = await GetAssignedShift(lineId, shiftId, actor, ct);
            var current = CheckVersion(shift, expectedVersion);
            if (current.StartsAt == start && current.EndsAt == end
                && DescribeBreaks(current.Breaks).SequenceEqual(DescribeBreaks(plannedBreaks)))
                throw Conflict("Plan düzeltmesi için saatleri veya molaları değiştir.");
            await EnsureNoPlanOverlap(lineId, shiftId, start, end, ct);
            AppendPlan(shift, current.Version + 1, start.ToUniversalTime(), end.ToUniversalTime(), plannedBreaks, actor.Id, reason);
            return shift.Id;
        }, token);
    }

    public Task<Guid> CloseAsync(Guid lineId, Guid shiftId, int expectedVersion, ProductionActor actor, CancellationToken token = default)
        => repository.ChangeAsync(lineId, async ct =>
        {
            var shift = await GetAssignedShift(lineId, shiftId, actor, ct);
            if (shift.ClosedAt is not null) return shift.Id;

            var plan = CheckVersion(shift, expectedVersion);
            var now = clock.GetUtcNow();
            if (plan.EndsAt > now) throw InvalidTime("Planlanan bitişten önce vardiya kapatılamaz.");
            shift.ClosedAt = now;
            return shift.Id;
        }, token);

    private async Task RequireLineSupervisor(Guid lineId, ProductionActor actor, CancellationToken token)
    {
        if (!actor.IsSupervisor || !await repository.IsLineSupervisorAsync(lineId, actor.Id, token))
            throw Forbidden("Bu hat için vardiya planlama yetkin yok.");
    }

    private async Task<Shift> GetAssignedShift(Guid lineId, Guid shiftId, ProductionActor actor, CancellationToken token)
    {
        var shift = await repository.GetShiftAsync(lineId, shiftId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Vardiya bu hatta bulunamadı.");
        if (!IsAssigned(shift, actor))
            throw Forbidden("Planı yalnızca bu vardiyaya atanmış sorumlu değiştirebilir.");
        return shift;
    }

    private static bool IsAssigned(Shift shift, ProductionActor actor)
        => actor.IsSupervisor && shift.Supervisors.Any(assignment => assignment.UserId == actor.Id);

    private async Task EnsureNoPlanOverlap(Guid lineId, Guid? excludedShiftId, DateTimeOffset start, DateTimeOffset end, CancellationToken token)
    {
        if (await repository.HasPlanOverlapAsync(lineId, excludedShiftId, start, end, token))
            throw Conflict("Bu saatler aynı hattın başka bir vardiya planıyla çakışıyor.");
    }

    private void AppendPlan(Shift shift, int version, DateTimeOffset start, DateTimeOffset end,
        List<ShiftBreak> breaks, string actorId, string? reason)
    {
        var plan = new ShiftPlan
        {
            Id = Guid.NewGuid(),
            ShiftId = shift.Id,
            Version = version,
            StartsAt = start,
            EndsAt = end,
            ChangedAt = clock.GetUtcNow(),
            ChangedBy = actorId,
            Reason = reason
        };
        plan.Breaks.AddRange(breaks);
        shift.Plans.Add(plan);
    }

    private static ShiftPlan CheckVersion(Shift shift, int expectedVersion)
    {
        var latest = shift.Plans.MaxBy(plan => plan.Version);
        if (latest is null || latest.Version != expectedVersion)
            throw Conflict("Vardiya planı değişti. Güncel planı kontrol edip işlemi tekrarla.");
        return latest;
    }

    private static DateTimeOffset LocalStart(DateOnly date, TimeOnly time)
    {
        if (date <= DateOnly.MinValue || date >= DateOnly.MaxValue.AddDays(-1))
            throw InvalidTime("Vardiya tarihi geçerli aralıkta olmalı.");
        return TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time), TimeZone);
    }

    private static List<ShiftBreak> ValidateBreaks(IReadOnlyList<BreakMinutes> breaks, double duration)
    {
        if (duration is <= 0 or > MaximumShiftMinutes)
            throw InvalidTime("Vardiya süresi sıfırdan büyük ve en fazla 24 saat olmalı.");

        var result = new List<ShiftBreak>();
        var lastEnd = 0;
        foreach (var interval in breaks.OrderBy(item => item.FromMinute))
        {
            if (interval.FromMinute < lastEnd || interval.FromMinute >= interval.ToMinute || interval.ToMinute > duration)
                throw InvalidTime("Molalar vardiyanın içinde olmalı ve birbiriyle çakışmamalı.");
            result.Add(new ShiftBreak { FromMinute = interval.FromMinute, ToMinute = interval.ToMinute });
            lastEnd = interval.ToMinute;
        }

        if (result.Sum(item => item.ToMinute - item.FromMinute) >= duration)
            throw InvalidTime("Molalar vardiya süresinin tamamını kaplayamaz.");
        return result;
    }

    internal static ShiftPlanDetails DescribePlan(ShiftPlan plan)
        => new(plan.Version, plan.StartsAt, plan.EndsAt, plan.ChangedAt, plan.ChangedBy, plan.Reason, DescribeBreaks(plan.Breaks));

    private static BreakMinutes[] DescribeBreaks(IEnumerable<ShiftBreak> breaks)
        => breaks.OrderBy(item => item.FromMinute).Select(item => new BreakMinutes(item.FromMinute, item.ToMinute)).ToArray();

    private static ProductionRuleException Conflict(string message) => new(ProductionError.Conflict, message);
    private static ProductionRuleException Forbidden(string message) => new(ProductionError.Forbidden, message);
    private static ProductionRuleException InvalidTime(string message) => new(ProductionError.InvalidTime, message);
}
