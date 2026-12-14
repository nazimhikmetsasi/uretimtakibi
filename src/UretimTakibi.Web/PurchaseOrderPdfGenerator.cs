using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using UretimTakibi.Application;

namespace UretimTakibi.Web;

public static class PurchaseOrderPdfGenerator
{
    public static byte[] Generate(PurchaseOrderDetail order)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Text("SATIN ALMA SİPARİŞİ").Bold().FontSize(16).AlignCenter();
                    col.Item().PaddingTop(10).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text($"Sipariş No: {order.OrderNo}").Bold();
                            c.Item().Text($"Tarih: {order.OrderDate.ToLocalTime():dd.MM.yyyy}");
                            c.Item().Text($"Durum: {order.Status}");
                        });
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("Tedarikçi:").Bold();
                            c.Item().Text(order.SupplierTitle);
                        });
                    });
                });

                page.Content().PaddingTop(20).Column(col =>
                {
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(30);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(3);
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });

                        table.Header(header =>
                        {
                            header.Cell().Text("#").Bold();
                            header.Cell().Text("Ürün Kodu").Bold();
                            header.Cell().Text("Ürün Adı").Bold();
                            header.Cell().AlignRight().Text("Miktar").Bold();
                            header.Cell().AlignRight().Text("Birim Fiyat").Bold();
                            header.Cell().AlignRight().Text("KDV %").Bold();
                            header.Cell().AlignRight().Text("Tutar").Bold();
                        });

                        var i = 0;
                        foreach (var line in order.Lines)
                        {
                            table.Cell().Text($"{++i}");
                            table.Cell().Text(line.ProductCode);
                            table.Cell().Text(line.ProductName);
                            table.Cell().AlignRight().Text(line.Quantity.ToString("N2"));
                            table.Cell().AlignRight().Text(line.UnitPrice.ToString("N4"));
                            table.Cell().AlignRight().Text($"%{line.VatRate * 100:N0}");
                            table.Cell().AlignRight().Text(line.LineTotal.ToString("N2"));
                        }
                    });

                    var vatGroups = order.Lines
                        .GroupBy(l => l.VatRate)
                        .Select(g => new { Rate = g.Key, Base = g.Sum(l => l.Quantity * l.UnitPrice), Vat = g.Sum(l => l.Quantity * l.UnitPrice * l.VatRate) });

                    col.Item().PaddingTop(15).AlignRight().Column(summary =>
                    {
                        foreach (var vg in vatGroups)
                            summary.Item().Text($"KDV Matrahı (%{vg.Rate * 100:N0}): {vg.Base:N2}  —  KDV: {vg.Vat:N2}");

                        var totalBeforeVat = order.Lines.Sum(l => l.Quantity * l.UnitPrice);
                        var totalVat = order.Lines.Sum(l => l.Quantity * l.UnitPrice * l.VatRate);
                        summary.Item().PaddingTop(5).Text($"Ara Toplam: {totalBeforeVat:N2}").Bold();
                        summary.Item().Text($"KDV Toplam: {totalVat:N2}").Bold();
                        summary.Item().Text($"Genel Toplam: {totalBeforeVat + totalVat:N2}").Bold().FontSize(12);
                    });
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span($"Oluşturan: {order.RequestedBy}");
                    if (order.ApprovedBy is not null)
                        x.Span($"  |  Onaylayan: {order.ApprovedBy}");
                });
            });
        }).GeneratePdf();
    }
}
