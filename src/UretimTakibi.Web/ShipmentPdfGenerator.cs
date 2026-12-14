using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Web;

public static class ShipmentPdfGenerator
{
    public static byte[] Generate(ShipmentDocument document)
    {
        var shipment = document.Shipment;
        var culture = CultureInfo.GetCultureInfo("tr-TR");
        var shippedAt = TimeZoneInfo.ConvertTime(shipment.ShipmentDate, ShiftSchedulingService.TimeZone);
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(style => style.FontSize(10));
                page.Header().Column(column =>
                {
                    column.Item().Text("SEVK İRSALİYESİ").Bold().FontSize(18);
                    column.Item().Text("Demo · İç sevk kaydı").FontColor(Colors.Grey.Darken2);
                    column.Item().PaddingTop(8).Text($"Belge No  {shipment.DocumentNo ?? shipment.ShipmentNo}").Bold();
                    column.Item().Text($"Sevkiyat  {shipment.ShipmentNo}  ·  Sipariş  {shipment.OrderNo}");
                    column.Item().Text($"Fiilî sevk  {shippedAt.ToString("dd.MM.yyyy HH:mm", culture)}");
                });
                page.Content().PaddingVertical(18).Column(column =>
                {
                    column.Spacing(14);
                    column.Item().Column(parties =>
                    {
                        parties.Item().Text("Çıkış Deposu").Bold();
                        parties.Item().Text(shipment.WarehouseName);
                        if (!string.IsNullOrWhiteSpace(document.WarehouseLocation))
                            parties.Item().Text(document.WarehouseLocation);
                        parties.Item().PaddingTop(8).Text("Alıcı").Bold();
                        parties.Item().Text(document.RecipientName);
                        if (!string.IsNullOrWhiteSpace(document.RecipientAddress))
                            parties.Item().Text(document.RecipientAddress);
                    });
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(4);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn();
                        });
                        table.Header(header =>
                        {
                            header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text("Ürün Kodu").Bold();
                            header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text("Ürün Adı").Bold();
                            header.Cell().Background(Colors.Grey.Lighten3).Padding(5).AlignRight().Text("Miktar").Bold();
                            header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text("Birim").Bold();
                        });
                        foreach (var line in shipment.Lines)
                        {
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(line.ProductCode);
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Column(product =>
                            {
                                product.Item().Text(line.ProductName);
                                if (line.PartLotCode is { } lotCode)
                                    product.Item().Text($"Parça lotu  {lotCode}").FontSize(8);
                            });
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5)
                                .AlignRight().Text(line.Quantity.ToString("0.######", culture));
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(line.Unit switch
                            {
                                ProductUnit.Piece => "Adet",
                                ProductUnit.Kg => "kg",
                                ProductUnit.Meter => "m",
                                _ => "—"
                            });
                        }
                    });
                    if (shipment.Notes is { } notes)
                        column.Item().Text(notes);
                    column.Item().Text($"Sevk eden  {shipment.DispatchedBy}");
                });
                page.Footer().AlignRight().Text(text =>
                {
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }
}
