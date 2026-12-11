using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed partial class ProductionService
{
    private static ReportDetails CompleteReportChange(WorkOrder order, PartLot lot, ProductionReport report, DateTimeOffset changedAt)
    {
        order.ActivityVersion++;
        var details = Details(report);
        if (order.ExternalOrderNumber is not { } externalOrderNumber) return details;

        var message = new ErpProductionMessage
        {
            ReportId = report.Id,
            Version = details.Version,
            ExternalOrderNumber = externalOrderNumber,
            PartLotCode = lot.Code,
            MaterialLotCode = lot.MaterialLot.Code,
            ShiftCode = details.ShiftCode,
            ProducedAt = details.ProducedAt,
            GoodQuantity = details.Good,
            ScrapQuantity = details.Scrap,
            QueuedAt = changedAt
        };
        report.ErpMessages.Add(message);
        return details with { ErpDelivery = DeliveryDetails(message) };
    }

    private static ErpDeliveryDetails DeliveryDetails(ErpProductionMessage message)
        => new(message.Version, message.QueuedAt, message.SentAt, message.LastFailure);
}
