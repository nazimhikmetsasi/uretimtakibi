namespace UretimTakibi.Application;

public sealed record ErpProductionResult(Guid ReportId, int Version, string ExternalOrderNumber, string PartLotCode,
    string MaterialLotCode, string ShiftCode, DateTimeOffset ProducedAt, int GoodQuantity, int ScrapQuantity);

public sealed record ErpReceiptAcknowledgement(string Outcome, Guid ReportId, int Version);

public sealed record ErpOrderResultTotals(string ExternalOrderNumber, int ReportCount, long GoodQuantity, long ScrapQuantity);
