using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed record UblInvoiceParty
{
    public string? Title { get; init; }
    public string? TaxNumber { get; init; }
    public string? TaxOffice { get; init; }
    public string? Address { get; init; }
    public string? District { get; init; }
    public string? City { get; init; }
}

public sealed partial class SalesService
{
    public async Task<byte[]?> ExportUblInvoiceDraftAsync(Guid id, UblInvoiceParty issuer, CancellationToken token = default)
    {
        var invoice = await repository.GetInvoiceAsync(id, token);
        if (invoice is null)
            return null;
        if (invoice.Status != InvoiceStatus.Approved)
            throw new ProductionRuleException(ProductionError.Conflict, "UBL-TR taslağı yalnızca onaylı satış faturalarından oluşturulabilir.");
        if (invoice.Lines.Count == 0 || invoice.Lines.Any(line => line.VatRate <= 0))
            throw new ProductionRuleException(ProductionError.InvalidQuantity,
                "Bu taslak pozitif KDV oranlı standart satış kalemlerini destekler. Yüzde sıfır KDV için gerekçe ve uygun fatura türü gerekir.");

        var buyer = new UblInvoiceParty
        {
            Title = invoice.Customer.Title,
            TaxNumber = invoice.Customer.TaxNumber,
            TaxOffice = invoice.Customer.TaxOffice,
            Address = invoice.Customer.Address,
            District = invoice.Customer.District,
            City = invoice.Customer.City
        };
        ValidateUblParty(issuer, "Satıcı ayarlarında");
        ValidateUblParty(buyer, "Müşteri firma kartında");

        var order = invoice.SalesOrderId is { } orderId ? await repository.GetOrderAsync(orderId, token) : null;
        var shipment = invoice.ShipmentId is { } shipmentId ? await repository.GetShipmentAsync(shipmentId, token) : null;
        try
        {
            return UblInvoiceXml.WriteDraft(invoice, issuer, buyer, order, shipment);
        }
        catch (ArgumentException)
        {
            throw new ProductionRuleException(ProductionError.InvalidReason,
                "Fatura veya firma bilgilerinde XML dosyasına yazılamayan karakter var.");
        }
    }

    private static void ValidateUblParty(UblInvoiceParty party, string location)
    {
        if (string.IsNullOrWhiteSpace(party.Title) || string.IsNullOrWhiteSpace(party.City)
            || string.IsNullOrWhiteSpace(party.District) || party.TaxNumber?.Trim() is not { Length: 10 } taxNumber
            || taxNumber.Any(digit => !char.IsAsciiDigit(digit)))
            throw new ProductionRuleException(ProductionError.InvalidReason,
                $"{location} unvan, 10 haneli VKN, il ve ilçe bilgilerini tamamlayın.");
    }
}

internal static class UblInvoiceXml
{
    private static readonly XNamespace Invoice = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    private static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    private static readonly XNamespace Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private static readonly XNamespace Ext = "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2";
    private static readonly XNamespace Draft = "urn:uretimtakibi:ubl-tr:unsigned-draft:1";
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static byte[] WriteDraft(SalesInvoice invoice, UblInvoiceParty issuer, UblInvoiceParty buyer,
        SalesOrder? order, Shipment? shipment)
    {
        var lines = invoice.Lines.OrderBy(line => line.Id).ToArray();
        var document = new XDocument(new XElement(Invoice + "Invoice",
            new XAttribute(XNamespace.Xmlns + "cbc", Cbc.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "cac", Cac.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "ext", Ext.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "draft", Draft.NamespaceName),
            new XElement(Ext + "UBLExtensions", new XElement(Ext + "UBLExtension",
                new XElement(Ext + "ExtensionContent", new XElement(Draft + "UnsignedDraft", true)))),
            Basic("UBLVersionID", "2.1"),
            Basic("CustomizationID", "TR1.2"),
            Basic("ProfileID", "TEMELFATURA"),
            Basic("ID", invoice.InvoiceNo),
            Basic("CopyIndicator", false),
            Basic("UUID", invoice.Id.ToString("D")),
            Basic("IssueDate", DateText(invoice.InvoiceDate)),
            Basic("InvoiceTypeCode", "SATIS"),
            Basic("Note", "İmzasız proje taslağı. Resmî e-Fatura işlemlerinde kullanılamaz."),
            TextIfPresent("Note", invoice.Notes),
            Basic("DocumentCurrencyCode", "TRY"),
            Basic("LineCountNumeric", lines.Length),
            order is null ? null : new XElement(Cac + "OrderReference",
                Basic("ID", order.OrderNo), Basic("IssueDate", DateText(order.OrderDate))),
            shipment is null ? null : new XElement(Cac + "DespatchDocumentReference",
                Basic("ID", shipment.DocumentNo ?? shipment.ShipmentNo),
                Basic("IssueDate", DateText(TimeZoneInfo.ConvertTime(shipment.ShipmentDate, ShiftSchedulingService.TimeZone)))),
            SignaturePlaceholder(issuer),
            new XElement(Cac + "AccountingSupplierParty", Party(issuer)),
            new XElement(Cac + "AccountingCustomerParty", Party(buyer)),
            new XElement(Cac + "PaymentTerms", Basic("PaymentDueDate", DateText(invoice.DueDate))),
            new XElement(Cac + "TaxTotal", Money("TaxAmount", invoice.TotalVat),
                lines.GroupBy(line => line.VatRate).OrderBy(group => group.Key)
                    .Select(group => TaxSubtotal(group.Sum(line => line.NetAmount), group.Sum(line => line.VatAmount), group.Key))),
            new XElement(Cac + "LegalMonetaryTotal",
                Money("LineExtensionAmount", invoice.TotalBeforeVat + invoice.TotalDiscount),
                Money("TaxExclusiveAmount", invoice.TotalBeforeVat),
                Money("TaxInclusiveAmount", invoice.GrandTotal),
                invoice.TotalDiscount > 0 ? Money("AllowanceTotalAmount", invoice.TotalDiscount) : null,
                Money("PayableAmount", invoice.GrandTotal)),
            lines.Select((line, index) => InvoiceLine(line, index + 1))));

        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true }))
            document.Save(writer);
        return stream.ToArray();
    }

    private static XElement Party(UblInvoiceParty party) =>
        new(Cac + "Party",
            new XElement(Cac + "PartyIdentification", Identifier(party.TaxNumber, "VKN")),
            new XElement(Cac + "PartyName", Basic("Name", party.Title!.Trim())),
            new XElement(Cac + "PostalAddress",
                TextIfPresent("StreetName", party.Address),
                Basic("CitySubdivisionName", party.District!.Trim()),
                Basic("CityName", party.City!.Trim()),
                new XElement(Cac + "Country", Basic("IdentificationCode", "TR"), Basic("Name", "Türkiye"))),
            string.IsNullOrWhiteSpace(party.TaxOffice) ? null : new XElement(Cac + "PartyTaxScheme",
                new XElement(Cac + "TaxScheme", Basic("Name", party.TaxOffice.Trim()))));

    // UBL-TR XSD expects signature metadata. The attachment stays empty in an unsigned draft.
    private static XElement SignaturePlaceholder(UblInvoiceParty issuer) =>
        new(Cac + "Signature",
            Identifier(issuer.TaxNumber, "VKN_TCKN"),
            new XElement(Cac + "SignatoryParty", Party(issuer).Elements()),
            new XElement(Cac + "DigitalSignatureAttachment"));

    private static XElement InvoiceLine(SalesInvoiceLine line, int index) =>
        new(Cac + "InvoiceLine",
            Basic("ID", index),
            new XElement(Cbc + "InvoicedQuantity", new XAttribute("unitCode", UnitCode(line.Product.Unit)), line.Quantity),
            Money("LineExtensionAmount", line.NetAmount),
            line.DiscountAmount <= 0 ? null : new XElement(Cac + "AllowanceCharge",
                Basic("ChargeIndicator", false),
                Basic("AllowanceChargeReason", "İskonto"),
                Basic("MultiplierFactorNumeric", line.DiscountRate),
                Money("Amount", line.DiscountAmount),
                Money("BaseAmount", line.NetAmount + line.DiscountAmount)),
            new XElement(Cac + "TaxTotal", Money("TaxAmount", line.VatAmount), TaxSubtotal(line.NetAmount, line.VatAmount, line.VatRate)),
            new XElement(Cac + "Item", Basic("Name", line.Product.Name),
                new XElement(Cac + "SellersItemIdentification", Basic("ID", line.Product.Code))),
            new XElement(Cac + "Price", Money("PriceAmount", line.UnitPrice)));

    private static XElement TaxSubtotal(decimal taxable, decimal tax, decimal vatRate) =>
        new(Cac + "TaxSubtotal",
            Money("TaxableAmount", taxable),
            Money("TaxAmount", tax),
            Basic("Percent", vatRate * 100),
            new XElement(Cac + "TaxCategory", new XElement(Cac + "TaxScheme",
                Basic("Name", "Katma Değer Vergisi"), Basic("TaxTypeCode", "0015"))));

    private static string UnitCode(ProductUnit unit) => unit switch
    {
        ProductUnit.Piece => "NIU",
        ProductUnit.Kg => "KGM",
        ProductUnit.Meter => "MTR",
        _ => throw new ProductionRuleException(ProductionError.InvalidQuantity, "Faturadaki ürün birimi UBL-TR taslağında desteklenmiyor.")
    };

    private static XElement Basic(string name, object value) => new(Cbc + name, value);
    private static XElement Money(string name, decimal value) => new(Cbc + name, new XAttribute("currencyID", "TRY"), value);
    private static XElement Identifier(string? value, string scheme) => new(Cbc + "ID", new XAttribute("schemeID", scheme), value!.Trim());
    private static XElement? TextIfPresent(string name, string? text) => string.IsNullOrWhiteSpace(text) ? null : Basic(name, text.Trim());
    private static string DateText(DateTimeOffset date) => date.ToString("yyyy-MM-dd", Invariant);
}
