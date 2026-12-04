// ====================================================================
// Planilla - ExportacionService (Rediseño C-012)
// Actualizado: 2026-02-20
// Exporta los 5 reportes a Excel (ClosedXML) y PDF (QuestPDF)
// ====================================================================

using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Vorluno.Planilla.Application.DTOs.Reportes;
using Vorluno.Planilla.Application.Helpers;

namespace Vorluno.Planilla.Infrastructure.Services;

/// <summary>
/// Servicio para exportar los 5 reportes de planilla a Excel y PDF.
/// Usa ClosedXML para .xlsx y QuestPDF Community para .pdf.
/// </summary>
public class ExportacionService
{

    // ====================================================================
    // Tema visual compartido para PDFs
    // ====================================================================

    private static class PdfTheme
    {
        // Primario del sistema: verde (primary-600 Tailwind)
        public const string PrimaryDark   = "#047857";   // primary-700 — barras, bordes fuertes
        public const string PrimaryMedium = "#059669";   // primary-600 — URL footer, acentos

        // Dark header / neto a recibir
        public const string DarkBg        = "#0a1929";   // navy-950 del sistema

        // Footer
        public const string FooterBg      = "#f1f5f9";
        public const string FooterText    = "#64748b";

        // Colores de tabla ingresos/deducciones
        public const string IngresoBg      = "#dcfce7";  // green-100
        public const string IngresoText    = "#15803d";  // green-700
        public const string IngresoHeader  = "#16a34a";  // green-600
        public const string DeduccionBg    = "#fee2e2";  // red-100
        public const string DeduccionText  = "#b91c1c";  // red-700
        public const string DeduccionHeader = "#dc2626"; // red-600

        // Branding
        public const string BrandUrl      = "pagly.clau.com.pa";
    }

    private static void BuildProfessionalFooter(PageDescriptor page, string nombreEmpresa)
    {
        page.Footer().Element(footer =>
        {
            footer
                .BorderTop(1).BorderColor(PdfTheme.PrimaryDark)
                .Background(PdfTheme.FooterBg)
                .PaddingVertical(4).PaddingHorizontal(8)
                .Row(row =>
                {
                    row.RelativeItem().AlignLeft().Text(t =>
                    {
                        t.Span($"{nombreEmpresa}  ·  Generado: ").FontSize(7).FontColor(PdfTheme.FooterText);
                        t.Span($"{DateTimeHelper.NowPanama():dd/MM/yyyy HH:mm}").FontSize(7).FontColor(PdfTheme.FooterText);
                    });

                    row.ConstantItem(80).AlignCenter().Text(t =>
                    {
                        t.Span("Página ").FontSize(7).FontColor(PdfTheme.FooterText);
                        t.CurrentPageNumber().FontSize(7).FontColor(PdfTheme.FooterText);
                        t.Span(" de ").FontSize(7).FontColor(PdfTheme.FooterText);
                        t.TotalPages().FontSize(7).FontColor(PdfTheme.FooterText);
                    });

                    row.ConstantItem(120).AlignRight()
                        .Text(PdfTheme.BrandUrl)
                        .FontSize(7).FontColor(PdfTheme.PrimaryMedium);
                });
        });
    }

    // ====================================================================
    // Helpers privados
    // ====================================================================

    private static void AplicarEstiloEncabezado(IXLWorksheet ws, string titulo, string empresa, string ruc, string periodo, int columnas)
    {
        ws.Cell("A1").Value = empresa;
        ws.Cell("A1").Style.Font.Bold = true;
        ws.Cell("A1").Style.Font.FontSize = 14;
        ws.Range(1, 1, 1, columnas).Merge();

        ws.Cell("A2").Value = $"RUC: {ruc}";
        ws.Cell("A3").Value = $"Período: {periodo}";
        ws.Cell("A4").Value = titulo;
        ws.Cell("A4").Style.Font.Bold = true;
    }

    private static void AplicarEstiloHeaderFila(IXLWorksheet ws, int fila, int columnas)
    {
        var rng = ws.Range(fila, 1, fila, columnas);
        rng.Style.Font.Bold = true;
        rng.Style.Fill.BackgroundColor = XLColor.LightGray;
        rng.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        rng.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
    }

    private static void AplicarEstiloTotales(IXLWorksheet ws, int fila, int columnas)
    {
        var rng = ws.Range(fila, 1, fila, columnas);
        rng.Style.Font.Bold = true;
        rng.Style.Fill.BackgroundColor = XLColor.LightYellow;
    }

    // ====================================================================
    // REPORTE 1: Planilla Regular — Excel
    // ====================================================================

    /// <summary>Exporta la Planilla Regular a Excel con horas y deducciones resumidas.</summary>
    public byte[] ExportarExcelPlanillaRegular(ReportePlanillaRegularDto reporte)
    {
        if (!reporte.Empleados.Any())
            return Array.Empty<byte>();

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Planilla Regular");

        const int cols = 20;
        var tituloExcel = reporte.EsSinDeducciones
            ? $"PLANILLA SIN DEDUCCIONES LEGALES — {reporte.Estado}"
            : $"PLANILLA REGULAR — {reporte.Estado}";
        AplicarEstiloEncabezado(ws, tituloExcel, reporte.NombreEmpresa, reporte.Ruc, reporte.Periodo, cols);
        ws.Cell("A5").Value = $"Generado: {DateTimeHelper.NowPanama():dd/MM/yyyy HH:mm}  |  N° Planilla: {reporte.NumeroPlanilla}  |  Fecha de Pago: {reporte.FechaPago:dd/MM/yyyy}";

        var hr = 7;
        ws.Cell(hr, 1).Value = "Cédula";
        ws.Cell(hr, 2).Value = "Nombre";
        ws.Cell(hr, 3).Value = "H. Regulares";
        ws.Cell(hr, 4).Value = "H. Domingo";
        ws.Cell(hr, 5).Value = "H. Feriado";
        ws.Cell(hr, 6).Value = "H. Extra";
        ws.Cell(hr, 7).Value = "H. Exceso";
        ws.Cell(hr, 8).Value = "Monto Exceso";
        ws.Cell(hr, 9).Value = "Sal. Bruto";
        ws.Cell(hr, 10).Value = "CSS Emp.";
        ws.Cell(hr, 11).Value = "SE Emp.";
        ws.Cell(hr, 12).Value = "ISR";
        ws.Cell(hr, 13).Value = "Acreedores";
        ws.Cell(hr, 14).Value = "P. Alim.";
        ws.Cell(hr, 15).Value = "Embargos";
        ws.Cell(hr, 16).Value = "Volunt.";
        ws.Cell(hr, 17).Value = "Total Ded.";
        ws.Cell(hr, 18).Value = "Sal. Neto";
        ws.Cell(hr, 19).Value = "Limitación";
        ws.Cell(hr, 20).Value = "Razón";
        AplicarEstiloHeaderFila(ws, hr, cols);

        var row = hr + 1;
        foreach (var emp in reporte.Empleados)
        {
            ws.Cell(row, 1).Value = emp.Cedula;
            ws.Cell(row, 2).Value = emp.NombreCompleto;
            ws.Cell(row, 3).Value = emp.HorasRegulares;
            ws.Cell(row, 4).Value = emp.HorasDomingo;
            ws.Cell(row, 5).Value = emp.HorasFeriado;
            ws.Cell(row, 6).Value = emp.HorasExtra;
            ws.Cell(row, 7).Value = emp.HorasExtraExceso;
            ws.Cell(row, 8).Value = emp.MontoHorasExtraExceso;
            ws.Cell(row, 9).Value = emp.SalarioBruto;
            ws.Cell(row, 10).Value = emp.CssEmpleado;
            ws.Cell(row, 11).Value = emp.SeEmpleado;
            ws.Cell(row, 12).Value = emp.Isr;
            ws.Cell(row, 13).Value = emp.TotalAcreedores;
            ws.Cell(row, 14).Value = emp.PensionAlimenticia;
            ws.Cell(row, 15).Value = emp.Embargos;
            ws.Cell(row, 16).Value = emp.DeduccionesVoluntarias;
            ws.Cell(row, 17).Value = emp.TotalDeducciones;
            ws.Cell(row, 18).Value = emp.SalarioNeto;
            ws.Cell(row, 19).Value = emp.TuvoLimitacion ? "SI" : "";
            ws.Cell(row, 20).Value = emp.RazonLimitacion ?? "";

            ws.Range(row, 3, row, 8).Style.NumberFormat.Format = "#,##0.00";
            ws.Range(row, 9, row, 18).Style.NumberFormat.Format = "#,##0.00";

            if (emp.TuvoLimitacion)
                ws.Cell(row, 19).Style.Fill.BackgroundColor = XLColor.Orange;

            row++;

            // Sub-tabla desglose de horas
            if (emp.DesgloseHoras.Count > 0)
            {
                // Encabezado desglose
                ws.Cell(row, 2).Value = "  Tipo/Concepto";
                ws.Cell(row, 3).Value = "Horas";
                ws.Cell(row, 4).Value = "Tarifa x Hora";
                ws.Cell(row, 5).Value = "Valor";
                var desgloseHeaderRange = ws.Range(row, 2, row, 5);
                desgloseHeaderRange.Style.Font.Bold = true;
                desgloseHeaderRange.Style.Font.FontSize = 8;
                desgloseHeaderRange.Style.Fill.BackgroundColor = XLColor.LightCyan;
                row++;

                foreach (var linea in emp.DesgloseHoras)
                {
                    ws.Cell(row, 2).Value = $"    {linea.TipoConcepto}";
                    ws.Cell(row, 3).Value = linea.Horas;
                    ws.Cell(row, 4).Value = linea.TarifaPorHora;
                    ws.Cell(row, 5).Value = linea.Valor;
                    ws.Cell(row, 2).Style.Font.FontSize = 8;
                    ws.Cell(row, 2).Style.Font.Italic = true;
                    ws.Range(row, 3, row, 5).Style.NumberFormat.Format = "#,##0.00";
                    ws.Range(row, 3, row, 5).Style.Font.FontSize = 8;
                    ws.Range(row, 3, row, 5).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                    row++;
                }
            }
        }

        ws.Cell(row, 2).Value = "TOTALES";
        ws.Cell(row, 3).Value = reporte.Totales.TotalEmpleados;
        ws.Cell(row, 7).Value = reporte.Totales.TotalHorasExtraExceso;
        ws.Cell(row, 8).Value = reporte.Totales.TotalMontoHorasExtraExceso;
        ws.Cell(row, 9).Value = reporte.Totales.TotalBruto;
        ws.Cell(row, 10).Value = reporte.Totales.TotalCss;
        ws.Cell(row, 11).Value = reporte.Totales.TotalSe;
        ws.Cell(row, 12).Value = reporte.Totales.TotalIsr;
        ws.Cell(row, 13).Value = reporte.Totales.TotalAcreedores;
        ws.Cell(row, 14).Value = reporte.Totales.TotalPensionAlimenticia;
        ws.Cell(row, 15).Value = reporte.Totales.TotalEmbargos;
        ws.Cell(row, 16).Value = reporte.Totales.TotalDeduccionesVoluntarias;
        ws.Cell(row, 17).Value = reporte.Totales.TotalDeducciones;
        ws.Cell(row, 18).Value = reporte.Totales.TotalNeto;
        AplicarEstiloTotales(ws, row, cols);
        ws.Range(row, 7, row, 18).Style.NumberFormat.Format = "#,##0.00";

        ws.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    // ====================================================================
    // REPORTE 1: Planilla Regular — PDF
    // ====================================================================

    /// <summary>Exporta la Planilla Regular a PDF en orientación Landscape.</summary>
    public byte[] ExportarPdfPlanillaRegular(ReportePlanillaRegularDto reporte)
    {
        if (!reporte.Empleados.Any())
            return Array.Empty<byte>();

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter.Landscape());
                page.Margin(1, Unit.Centimetre);

                page.Header().Column(col =>
                {
                    col.Item().Height(4).Background(PdfTheme.PrimaryDark);
                    col.Item().PaddingTop(4).Text(reporte.NombreEmpresa).FontSize(14).Bold();
                    col.Item().Text($"RUC: {reporte.Ruc}").FontSize(9);
                    var tituloPdf = reporte.EsSinDeducciones
                        ? $"PLANILLA SIN DEDUCCIONES LEGALES — {reporte.NumeroPlanilla} — {reporte.Periodo} — {reporte.Estado}"
                        : $"PLANILLA REGULAR — {reporte.NumeroPlanilla} — {reporte.Periodo} — {reporte.Estado}";
                    col.Item().Text(tituloPdf).FontSize(11).Bold();
                    col.Item().Background("#f1f5f9").Padding(4).Row(infoRow =>
                    {
                        infoRow.RelativeItem().Text($"N° Planilla: {reporte.NumeroPlanilla}").FontSize(8);
                        infoRow.RelativeItem().AlignCenter().Text($"Período: {reporte.Periodo}").FontSize(8);
                        infoRow.RelativeItem().AlignRight().Text($"Fecha de Pago: {reporte.FechaPago:dd/MM/yyyy}").FontSize(8);
                    });
                    col.Item().PaddingBottom(6);
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(1.4f); // Cédula
                        cols.RelativeColumn(2.5f); // Nombre
                        cols.RelativeColumn(0.9f); // H. Reg
                        cols.RelativeColumn(0.9f); // H. Dom
                        cols.RelativeColumn(0.9f); // H. Fer
                        cols.RelativeColumn(0.9f); // H. Ext
                        cols.RelativeColumn(0.9f); // H. Exc
                        cols.RelativeColumn(1.2f); // Mto. Exc
                        cols.RelativeColumn(1.5f); // Bruto
                        cols.RelativeColumn(1.3f); // CSS
                        cols.RelativeColumn(1.3f); // SE
                        cols.RelativeColumn(1.3f); // ISR
                        cols.RelativeColumn(1.3f); // Acreed
                        cols.RelativeColumn(1.1f); // P.Alim
                        cols.RelativeColumn(1.1f); // Embar
                        cols.RelativeColumn(1.1f); // Volunt
                        cols.RelativeColumn(1.3f); // Tot.Ded
                        cols.RelativeColumn(1.5f); // Neto
                    });

                    table.Header(header =>
                    {
                        var bg = PdfTheme.PrimaryDark;
                        header.Cell().Background(bg).Padding(3).Text("Cédula").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).Text("Nombre").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignCenter().Text("H.Reg").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignCenter().Text("H.Dom").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignCenter().Text("H.Fer").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignCenter().Text("H.Ext").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignCenter().Text("H.Exc").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Mto.Exc").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Bruto").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("CSS").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("SE").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("ISR").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Acreed.").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("P.Alim").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Embar.").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Volunt.").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Tot.Ded").Bold().FontSize(6).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Neto").Bold().FontSize(6).FontColor("#ffffff");
                    });

                    var altRow = 0;
                    foreach (var emp in reporte.Empleados)
                    {
                        var baseRowBg = (altRow++ % 2 == 0) ? "#ffffff" : "#f8fafc";
                        var rowBg = emp.TuvoLimitacion ? "#fff3e0" : baseRowBg;  // Orange.Lighten4 ≈ #fff3e0
                        table.Cell().Background(rowBg).Padding(2).Text(emp.Cedula).FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).Text(emp.NombreCompleto).FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignCenter().Text(emp.HorasRegulares > 0 ? $"{emp.HorasRegulares:N1}" : "").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignCenter().Text(emp.HorasDomingo > 0 ? $"{emp.HorasDomingo:N1}" : "").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignCenter().Text(emp.HorasFeriado > 0 ? $"{emp.HorasFeriado:N1}" : "").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignCenter().Text(emp.HorasExtra > 0 ? $"{emp.HorasExtra:N1}" : "").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignCenter().Text(emp.HorasExtraExceso > 0 ? $"{emp.HorasExtraExceso:N1}" : "").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignRight().Text(emp.MontoHorasExtraExceso > 0 ? $"B/.{emp.MontoHorasExtraExceso:N2}" : "").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignRight().Text($"B/.{emp.SalarioBruto:N2}").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignRight().Text($"B/.{emp.CssEmpleado:N2}").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignRight().Text($"B/.{emp.SeEmpleado:N2}").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignRight().Text(emp.Isr > 0 ? $"B/.{emp.Isr:N2}" : "").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignRight().Text(emp.TotalAcreedores > 0 ? $"B/.{emp.TotalAcreedores:N2}" : "").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignRight().Text(emp.PensionAlimenticia > 0 ? $"B/.{emp.PensionAlimenticia:N2}" : "").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignRight().Text(emp.Embargos > 0 ? $"B/.{emp.Embargos:N2}" : "").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignRight().Text(emp.DeduccionesVoluntarias > 0 ? $"B/.{emp.DeduccionesVoluntarias:N2}" : "").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignRight().Text($"B/.{emp.TotalDeducciones:N2}").FontSize(6);
                        table.Cell().Background(rowBg).Padding(2).AlignRight().Text($"B/.{emp.SalarioNeto:N2}").FontSize(6);

                        // Desglose de horas: ocupa las 18 columnas con una mini-tabla
                        if (emp.DesgloseHoras.Count > 0)
                        {
                            table.Cell().ColumnSpan(18).PaddingLeft(20).PaddingBottom(4).Table(inner =>
                            {
                                inner.ColumnsDefinition(ic =>
                                {
                                    ic.RelativeColumn(4);   // Tipo/Concepto
                                    ic.RelativeColumn(1.5f); // Horas
                                    ic.RelativeColumn(2);   // Tarifa
                                    ic.RelativeColumn(2);   // Valor
                                });

                                inner.Header(ih =>
                                {
                                    var hbg = Colors.LightBlue.Lighten3;
                                    ih.Cell().Background(hbg).Padding(2).Text("Tipo/Concepto").Bold().FontSize(7);
                                    ih.Cell().Background(hbg).Padding(2).AlignCenter().Text("Horas").Bold().FontSize(7);
                                    ih.Cell().Background(hbg).Padding(2).AlignRight().Text("Tarifa x Hora").Bold().FontSize(7);
                                    ih.Cell().Background(hbg).Padding(2).AlignRight().Text("Valor").Bold().FontSize(7);
                                });

                                foreach (var linea in emp.DesgloseHoras)
                                {
                                    inner.Cell().Padding(2).Text(linea.TipoConcepto).FontSize(7);
                                    inner.Cell().Padding(2).AlignCenter().Text($"{linea.Horas:N2}").FontSize(7);
                                    inner.Cell().Padding(2).AlignRight().Text($"B/.{linea.TarifaPorHora:N4}").FontSize(7);
                                    inner.Cell().Padding(2).AlignRight().Text($"B/.{linea.Valor:N2}").FontSize(7);
                                }
                            });
                        }
                    }

                    // Fila totales
                    var totBg = Colors.Yellow.Lighten3;
                    table.Cell().Background(totBg).Padding(2).Text($"Total: {reporte.Totales.TotalEmpleados} emp.").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).Text("TOTALES").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).Text("").FontSize(6);
                    table.Cell().Background(totBg).Padding(2).Text("").FontSize(6);
                    table.Cell().Background(totBg).Padding(2).Text("").FontSize(6);
                    table.Cell().Background(totBg).Padding(2).Text("").FontSize(6);
                    table.Cell().Background(totBg).Padding(2).AlignCenter().Text(reporte.Totales.TotalHorasExtraExceso > 0 ? $"{reporte.Totales.TotalHorasExtraExceso:N1}" : "").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text(reporte.Totales.TotalMontoHorasExtraExceso > 0 ? $"B/.{reporte.Totales.TotalMontoHorasExtraExceso:N2}" : "").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.TotalBruto:N2}").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.TotalCss:N2}").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.TotalSe:N2}").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.TotalIsr:N2}").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.TotalAcreedores:N2}").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text(reporte.Totales.TotalPensionAlimenticia > 0 ? $"B/.{reporte.Totales.TotalPensionAlimenticia:N2}" : "").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text(reporte.Totales.TotalEmbargos > 0 ? $"B/.{reporte.Totales.TotalEmbargos:N2}" : "").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text(reporte.Totales.TotalDeduccionesVoluntarias > 0 ? $"B/.{reporte.Totales.TotalDeduccionesVoluntarias:N2}" : "").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.TotalDeducciones:N2}").Bold().FontSize(6);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.TotalNeto:N2}").Bold().FontSize(6);
                });

                BuildProfessionalFooter(page, reporte.NombreEmpresa);
            });
        });

        return document.GeneratePdf();
    }

    // ====================================================================
    // REPORTE 2: Mensual — Excel
    // ====================================================================

    /// <summary>Exporta el Reporte Mensual consolidado a Excel.</summary>
    public byte[] ExportarExcelMensual(ReporteMensualDto reporte)
    {
        if (!reporte.Empleados.Any())
            return Array.Empty<byte>();

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add(reporte.EsSinDeducciones ? "Pagos sin deducciones" : "Reporte Mensual");

        const int cols = 12;
        AplicarEstiloEncabezado(ws, $"{(reporte.EsSinDeducciones ? "PAGOS SIN DEDUCCIONES" : "REPORTE MENSUAL")} — {reporte.NombreMes} {reporte.Anio}", reporte.NombreEmpresa, reporte.Ruc, $"{reporte.NombreMes} {reporte.Anio}", cols);

        if (reporte.PeriodosIncluidos.Any())
            ws.Cell("A6").Value = $"Planillas incluidas: {string.Join(", ", reporte.PeriodosIncluidos)}";

        var hr = 8;
        ws.Cell(hr, 1).Value = "Cédula";
        ws.Cell(hr, 2).Value = "Nombre";
        ws.Cell(hr, 3).Value = "Total Bruto";
        ws.Cell(hr, 4).Value = "Total CSS";
        ws.Cell(hr, 5).Value = "Total SE";
        ws.Cell(hr, 6).Value = "Total ISR";
        ws.Cell(hr, 7).Value = "Acreedores";
        ws.Cell(hr, 8).Value = "P. Alim.";
        ws.Cell(hr, 9).Value = "Embargos";
        ws.Cell(hr, 10).Value = "Volunt.";
        ws.Cell(hr, 11).Value = "Total Ded.";
        ws.Cell(hr, 12).Value = "Total Neto";
        AplicarEstiloHeaderFila(ws, hr, cols);

        var row = hr + 1;
        foreach (var emp in reporte.Empleados)
        {
            ws.Cell(row, 1).Value = emp.Cedula;
            ws.Cell(row, 2).Value = emp.NombreCompleto;
            ws.Cell(row, 3).Value = emp.TotalBruto;
            ws.Cell(row, 4).Value = emp.TotalCss;
            ws.Cell(row, 5).Value = emp.TotalSe;
            ws.Cell(row, 6).Value = emp.TotalIsr;
            ws.Cell(row, 7).Value = emp.TotalAcreedores;
            ws.Cell(row, 8).Value = emp.TotalPensionAlimenticia;
            ws.Cell(row, 9).Value = emp.TotalEmbargos;
            ws.Cell(row, 10).Value = emp.TotalDeduccionesVoluntarias;
            ws.Cell(row, 11).Value = emp.TotalDeducciones;
            ws.Cell(row, 12).Value = emp.TotalNeto;
            ws.Range(row, 3, row, 12).Style.NumberFormat.Format = "#,##0.00";
            row++;
        }

        ws.Cell(row, 2).Value = "TOTALES";
        ws.Cell(row, 3).Value = reporte.Totales.GranTotalBruto;
        ws.Cell(row, 4).Value = reporte.Totales.GranTotalCss;
        ws.Cell(row, 5).Value = reporte.Totales.GranTotalSe;
        ws.Cell(row, 6).Value = reporte.Totales.GranTotalIsr;
        ws.Cell(row, 7).Value = reporte.Totales.GranTotalAcreedores;
        ws.Cell(row, 8).Value = reporte.Totales.GranTotalPensionAlimenticia;
        ws.Cell(row, 9).Value = reporte.Totales.GranTotalEmbargos;
        ws.Cell(row, 10).Value = reporte.Totales.GranTotalDeduccionesVoluntarias;
        ws.Cell(row, 11).Value = reporte.Totales.GranTotalDeducciones;
        ws.Cell(row, 12).Value = reporte.Totales.GranTotalNeto;
        AplicarEstiloTotales(ws, row, cols);
        ws.Range(row, 3, row, 12).Style.NumberFormat.Format = "#,##0.00";

        ws.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    // ====================================================================
    // REPORTE 2: Mensual — PDF
    // ====================================================================

    /// <summary>Exporta el Reporte Mensual consolidado a PDF.</summary>
    public byte[] ExportarPdfMensual(ReporteMensualDto reporte)
    {
        if (!reporte.Empleados.Any())
            return Array.Empty<byte>();

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter.Landscape());
                page.Margin(1, Unit.Centimetre);

                page.Header().Column(col =>
                {
                    col.Item().Height(4).Background(PdfTheme.PrimaryDark);
                    col.Item().PaddingTop(4).Text(reporte.NombreEmpresa).FontSize(14).Bold();
                    col.Item().Text($"RUC: {reporte.Ruc}").FontSize(9);
                    col.Item().Text($"{(reporte.EsSinDeducciones ? "PAGOS SIN DEDUCCIONES" : "REPORTE MENSUAL")} — {reporte.NombreMes} {reporte.Anio}").FontSize(12).Bold();
                    col.Item().Background("#f1f5f9").Padding(4).Row(infoRow =>
                    {
                        infoRow.RelativeItem().Text($"Período: {reporte.NombreMes} {reporte.Anio}").FontSize(8);
                        if (reporte.PeriodosIncluidos.Any())
                            infoRow.RelativeItem().AlignRight().Text($"Planillas: {string.Join(", ", reporte.PeriodosIncluidos)}").FontSize(8);
                    });
                    col.Item().PaddingBottom(6);
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(1.5f);  // Cédula
                        cols.RelativeColumn(2.8f);  // Nombre
                        cols.RelativeColumn(1.8f);  // Bruto
                        cols.RelativeColumn(1.5f);  // CSS
                        cols.RelativeColumn(1.5f);  // SE
                        cols.RelativeColumn(1.5f);  // ISR
                        cols.RelativeColumn(1.5f);  // Acreed
                        cols.RelativeColumn(1.3f);  // P.Alim
                        cols.RelativeColumn(1.3f);  // Embar
                        cols.RelativeColumn(1.3f);  // Volunt
                        cols.RelativeColumn(1.5f);  // Tot.Ded
                        cols.RelativeColumn(1.8f);  // Neto
                    });

                    table.Header(header =>
                    {
                        var bg = PdfTheme.PrimaryDark;
                        header.Cell().Background(bg).Padding(3).Text("Cédula").Bold().FontSize(7).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).Text("Nombre").Bold().FontSize(7).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Total Bruto").Bold().FontSize(7).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("CSS").Bold().FontSize(7).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("SE").Bold().FontSize(7).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("ISR").Bold().FontSize(7).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Acreed.").Bold().FontSize(7).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("P.Alim").Bold().FontSize(7).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Embar.").Bold().FontSize(7).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Volunt.").Bold().FontSize(7).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Tot.Ded").Bold().FontSize(7).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(3).AlignRight().Text("Total Neto").Bold().FontSize(7).FontColor("#ffffff");
                    });

                    var altRowM = 0;
                    foreach (var emp in reporte.Empleados)
                    {
                        var rowBgM = (altRowM++ % 2 == 0) ? "#ffffff" : "#f8fafc";
                        table.Cell().Background(rowBgM).Padding(2).Text(emp.Cedula).FontSize(7);
                        table.Cell().Background(rowBgM).Padding(2).Text(emp.NombreCompleto).FontSize(7);
                        table.Cell().Background(rowBgM).Padding(2).AlignRight().Text($"B/.{emp.TotalBruto:N2}").FontSize(7);
                        table.Cell().Background(rowBgM).Padding(2).AlignRight().Text($"B/.{emp.TotalCss:N2}").FontSize(7);
                        table.Cell().Background(rowBgM).Padding(2).AlignRight().Text($"B/.{emp.TotalSe:N2}").FontSize(7);
                        table.Cell().Background(rowBgM).Padding(2).AlignRight().Text(emp.TotalIsr > 0 ? $"B/.{emp.TotalIsr:N2}" : "").FontSize(7);
                        table.Cell().Background(rowBgM).Padding(2).AlignRight().Text(emp.TotalAcreedores > 0 ? $"B/.{emp.TotalAcreedores:N2}" : "").FontSize(7);
                        table.Cell().Background(rowBgM).Padding(2).AlignRight().Text(emp.TotalPensionAlimenticia > 0 ? $"B/.{emp.TotalPensionAlimenticia:N2}" : "").FontSize(7);
                        table.Cell().Background(rowBgM).Padding(2).AlignRight().Text(emp.TotalEmbargos > 0 ? $"B/.{emp.TotalEmbargos:N2}" : "").FontSize(7);
                        table.Cell().Background(rowBgM).Padding(2).AlignRight().Text(emp.TotalDeduccionesVoluntarias > 0 ? $"B/.{emp.TotalDeduccionesVoluntarias:N2}" : "").FontSize(7);
                        table.Cell().Background(rowBgM).Padding(2).AlignRight().Text($"B/.{emp.TotalDeducciones:N2}").FontSize(7);
                        table.Cell().Background(rowBgM).Padding(2).AlignRight().Text($"B/.{emp.TotalNeto:N2}").FontSize(7);
                    }

                    var totBg = Colors.Yellow.Lighten3;
                    table.Cell().Background(totBg).Padding(2).Text($"{reporte.Totales.TotalEmpleados} emp.").Bold().FontSize(7);
                    table.Cell().Background(totBg).Padding(2).Text("TOTALES").Bold().FontSize(7);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.GranTotalBruto:N2}").Bold().FontSize(7);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.GranTotalCss:N2}").Bold().FontSize(7);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.GranTotalSe:N2}").Bold().FontSize(7);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.GranTotalIsr:N2}").Bold().FontSize(7);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.GranTotalAcreedores:N2}").Bold().FontSize(7);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text(reporte.Totales.GranTotalPensionAlimenticia > 0 ? $"B/.{reporte.Totales.GranTotalPensionAlimenticia:N2}" : "").Bold().FontSize(7);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text(reporte.Totales.GranTotalEmbargos > 0 ? $"B/.{reporte.Totales.GranTotalEmbargos:N2}" : "").Bold().FontSize(7);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text(reporte.Totales.GranTotalDeduccionesVoluntarias > 0 ? $"B/.{reporte.Totales.GranTotalDeduccionesVoluntarias:N2}" : "").Bold().FontSize(7);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.GranTotalDeducciones:N2}").Bold().FontSize(7);
                    table.Cell().Background(totBg).Padding(2).AlignRight().Text($"B/.{reporte.Totales.GranTotalNeto:N2}").Bold().FontSize(7);
                });

                BuildProfessionalFooter(page, reporte.NombreEmpresa);
            });
        });

        return document.GeneratePdf();
    }

    // ====================================================================
    // REPORTE 3: Acreedores — Excel
    // ====================================================================

    /// <summary>
    /// Exporta el Reporte de Acreedores a Excel.
    /// Sheet 1: resumen por acreedor con datos bancarios.
    /// Sheet 2: detalle por acreedor con desglose de empleados.
    /// </summary>
    public byte[] ExportarExcelAcreedores(ReporteAcreedoresDto reporte)
    {
        if (!reporte.Acreedores.Any())
            return Array.Empty<byte>();

        using var workbook = new XLWorkbook();

        // Sheet 1: Consolidado
        var ws1 = workbook.Worksheets.Add("Acreedores");
        AplicarEstiloEncabezado(ws1, "REPORTE DE ACREEDORES", reporte.NombreEmpresa, reporte.Ruc, reporte.Periodo, 8);
        ws1.Cell("A5").Value = $"Generado: {reporte.FechaGeneracion:dd/MM/yyyy HH:mm}";

        var hr = 7;
        ws1.Cell(hr, 1).Value = "Acreedor";
        ws1.Cell(hr, 2).Value = "Tipo";
        ws1.Cell(hr, 3).Value = "Identificación";
        ws1.Cell(hr, 4).Value = "Banco";
        ws1.Cell(hr, 5).Value = "N° Cuenta";
        ws1.Cell(hr, 6).Value = "# Empleados";
        ws1.Cell(hr, 7).Value = "Total a Transferir";
        ws1.Cell(hr, 8).Value = "Notas";
        AplicarEstiloHeaderFila(ws1, hr, 8);

        var row = hr + 1;
        foreach (var acr in reporte.Acreedores)
        {
            ws1.Cell(row, 1).Value = acr.NombreAcreedor;
            ws1.Cell(row, 2).Value = acr.TipoAcreedor ?? "";
            ws1.Cell(row, 3).Value = acr.Identificacion ?? "";
            ws1.Cell(row, 4).Value = acr.Banco ?? "";
            ws1.Cell(row, 5).Value = acr.NumeroCuenta ?? "";
            ws1.Cell(row, 6).Value = acr.CantidadEmpleados;
            ws1.Cell(row, 7).Value = acr.TotalATransferir;
            ws1.Cell(row, 7).Style.NumberFormat.Format = "#,##0.00";
            row++;
        }

        ws1.Cell(row, 1).Value = "TOTALES";
        ws1.Cell(row, 6).Value = reporte.TotalAcreedores;
        ws1.Cell(row, 7).Value = reporte.GranTotal;
        ws1.Cell(row, 7).Style.NumberFormat.Format = "#,##0.00";
        AplicarEstiloTotales(ws1, row, 8);
        ws1.Columns().AdjustToContents();

        // Sheet 2: Detalle
        var ws2 = workbook.Worksheets.Add("Detalle por Acreedor");
        ws2.Cell("A1").Value = reporte.NombreEmpresa;
        ws2.Cell("A1").Style.Font.Bold = true;
        ws2.Cell("A1").Style.Font.FontSize = 14;
        ws2.Range("A1:H1").Merge();
        ws2.Cell("A2").Value = $"Período: {reporte.Periodo}  |  Generado: {reporte.FechaGeneracion:dd/MM/yyyy HH:mm}";

        var detRow = 4;
        foreach (var acr in reporte.Acreedores)
        {
            ws2.Cell(detRow, 1).Value = $"{acr.NombreAcreedor}  — Total: B/.{acr.TotalATransferir:N2}";
            ws2.Cell(detRow, 1).Style.Font.Bold = true;
            ws2.Cell(detRow, 1).Style.Font.FontSize = 11;
            detRow++;

            ws2.Cell(detRow, 1).Value = "Empleado";
            ws2.Cell(detRow, 2).Value = "Cédula";
            ws2.Cell(detRow, 3).Value = "Tipo";
            ws2.Cell(detRow, 4).Value = "Descripción";
            ws2.Cell(detRow, 5).Value = "Solicitado";
            ws2.Cell(detRow, 6).Value = "Aplicado";
            ws2.Cell(detRow, 7).Value = "Limitado";
            ws2.Cell(detRow, 8).Value = "Razón";
            ws2.Range(detRow, 1, detRow, 8).Style.Font.Bold = true;
            ws2.Range(detRow, 1, detRow, 8).Style.Fill.BackgroundColor = XLColor.LightBlue;
            detRow++;

            foreach (var det in acr.Empleados)
            {
                ws2.Cell(detRow, 1).Value = det.NombreEmpleado;
                ws2.Cell(detRow, 2).Value = det.Cedula ?? "";
                ws2.Cell(detRow, 3).Value = det.TipoDeduccion;
                ws2.Cell(detRow, 4).Value = det.Descripcion;
                ws2.Cell(detRow, 5).Value = det.MontoSolicitado;
                ws2.Cell(detRow, 6).Value = det.MontoAplicado;
                ws2.Cell(detRow, 7).Value = det.FueLimitado ? "SI" : "";
                ws2.Cell(detRow, 8).Value = det.RazonLimitacion ?? "";
                ws2.Range(detRow, 5, detRow, 6).Style.NumberFormat.Format = "#,##0.00";
                if (det.FueLimitado)
                    ws2.Cell(detRow, 7).Style.Fill.BackgroundColor = XLColor.Orange;
                detRow++;
            }
            detRow++;
        }

        ws2.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    // ====================================================================
    // REPORTE 3: Acreedores — PDF
    // ====================================================================

    /// <summary>Exporta el Reporte de Acreedores a PDF con tabla resumen y detalle por acreedor.</summary>
    public byte[] ExportarPdfAcreedores(ReporteAcreedoresDto reporte)
    {
        if (!reporte.Acreedores.Any())
            return Array.Empty<byte>();

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter.Landscape());
                page.Margin(1, Unit.Centimetre);

                page.Header().Column(col =>
                {
                    col.Item().Height(4).Background(PdfTheme.PrimaryDark);
                    col.Item().PaddingTop(4).Text(reporte.NombreEmpresa).FontSize(14).Bold();
                    col.Item().Text($"RUC: {reporte.Ruc}").FontSize(9);
                    col.Item().Text($"REPORTE DE ACREEDORES — {reporte.Periodo}").FontSize(12).Bold();
                    col.Item().Background("#f1f5f9").Padding(4).Row(infoRow =>
                    {
                        infoRow.RelativeItem().Text($"Período: {reporte.Periodo}").FontSize(8);
                        infoRow.RelativeItem().AlignCenter().Text($"Total a transferir: B/.{reporte.GranTotal:N2}").FontSize(8).Bold();
                        infoRow.RelativeItem().AlignRight().Text($"Generado: {reporte.FechaGeneracion:dd/MM/yyyy HH:mm}").FontSize(8);
                    });
                    col.Item().PaddingBottom(6);
                });

                page.Content().Column(contentCol =>
                {
                    // Tabla resumen
                    contentCol.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(3);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(1);
                            cols.RelativeColumn(2);
                        });

                        table.Header(header =>
                        {
                            var bg = PdfTheme.PrimaryDark;
                            header.Cell().Background(bg).Padding(4).Text("Acreedor").Bold().FontSize(8).FontColor("#ffffff");
                            header.Cell().Background(bg).Padding(4).Text("Tipo").Bold().FontSize(8).FontColor("#ffffff");
                            header.Cell().Background(bg).Padding(4).Text("Identificación").Bold().FontSize(8).FontColor("#ffffff");
                            header.Cell().Background(bg).Padding(4).Text("Banco").Bold().FontSize(8).FontColor("#ffffff");
                            header.Cell().Background(bg).Padding(4).Text("N° Cuenta").Bold().FontSize(8).FontColor("#ffffff");
                            header.Cell().Background(bg).Padding(4).AlignCenter().Text("Emp.").Bold().FontSize(8).FontColor("#ffffff");
                            header.Cell().Background(bg).Padding(4).AlignRight().Text("Total").Bold().FontSize(8).FontColor("#ffffff");
                        });

                        foreach (var acr in reporte.Acreedores)
                        {
                            table.Cell().Padding(3).Text(acr.NombreAcreedor).FontSize(8);
                            table.Cell().Padding(3).Text(acr.TipoAcreedor ?? "").FontSize(8);
                            table.Cell().Padding(3).Text(acr.Identificacion ?? "").FontSize(8);
                            table.Cell().Padding(3).Text(acr.Banco ?? "").FontSize(8);
                            table.Cell().Padding(3).Text(acr.NumeroCuenta ?? "").FontSize(8);
                            table.Cell().Padding(3).AlignCenter().Text(acr.CantidadEmpleados.ToString()).FontSize(8);
                            table.Cell().Padding(3).AlignRight().Text($"B/.{acr.TotalATransferir:N2}").Bold().FontSize(8);
                        }

                        var totBg = Colors.Yellow.Lighten3;
                        table.Cell().Background(totBg).Padding(3).Text("TOTALES").Bold().FontSize(8);
                        table.Cell().Background(totBg).Padding(3).Text("").FontSize(8);
                        table.Cell().Background(totBg).Padding(3).Text("").FontSize(8);
                        table.Cell().Background(totBg).Padding(3).Text("").FontSize(8);
                        table.Cell().Background(totBg).Padding(3).Text("").FontSize(8);
                        table.Cell().Background(totBg).Padding(3).AlignCenter().Text(reporte.TotalAcreedores.ToString()).Bold().FontSize(8);
                        table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.GranTotal:N2}").Bold().FontSize(8);
                    });

                    contentCol.Item().PaddingTop(16);

                    // Detalle por acreedor
                    foreach (var acr in reporte.Acreedores)
                    {
                        contentCol.Item().PaddingBottom(4)
                            .Background("#e8f5e9").BorderLeft(3).BorderColor(PdfTheme.PrimaryDark)
                            .PaddingVertical(4).PaddingHorizontal(8)
                            .Text($"Acreedor: {acr.NombreAcreedor}  —  Total: B/.{acr.TotalATransferir:N2}").FontSize(10).Bold();

                        contentCol.Item().Table(detTable =>
                        {
                            detTable.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(3);
                                cols.RelativeColumn(1.5f);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(3);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(3);
                            });

                            detTable.Header(header =>
                            {
                                var bg = PdfTheme.PrimaryDark;
                                header.Cell().Background(bg).Padding(3).Text("Empleado").Bold().FontSize(7).FontColor("#ffffff");
                                header.Cell().Background(bg).Padding(3).Text("Cédula").Bold().FontSize(7).FontColor("#ffffff");
                                header.Cell().Background(bg).Padding(3).Text("Tipo").Bold().FontSize(7).FontColor("#ffffff");
                                header.Cell().Background(bg).Padding(3).Text("Descripción").Bold().FontSize(7).FontColor("#ffffff");
                                header.Cell().Background(bg).Padding(3).AlignRight().Text("Solicitado").Bold().FontSize(7).FontColor("#ffffff");
                                header.Cell().Background(bg).Padding(3).AlignRight().Text("Aplicado").Bold().FontSize(7).FontColor("#ffffff");
                                header.Cell().Background(bg).Padding(3).Text("Razón Limitación").Bold().FontSize(7).FontColor("#ffffff");
                            });

                            foreach (var det in acr.Empleados)
                            {
                                var rowBg = det.FueLimitado ? Colors.Orange.Lighten4 : Colors.White;
                                detTable.Cell().Background(rowBg).Padding(2).Text(det.NombreEmpleado).FontSize(7);
                                detTable.Cell().Background(rowBg).Padding(2).Text(det.Cedula ?? "").FontSize(7);
                                detTable.Cell().Background(rowBg).Padding(2).Text(det.TipoDeduccion).FontSize(7);
                                detTable.Cell().Background(rowBg).Padding(2).Text(det.Descripcion).FontSize(7);
                                detTable.Cell().Background(rowBg).Padding(2).AlignRight().Text($"B/.{det.MontoSolicitado:N2}").FontSize(7);
                                detTable.Cell().Background(rowBg).Padding(2).AlignRight().Text($"B/.{det.MontoAplicado:N2}").FontSize(7);
                                detTable.Cell().Background(rowBg).Padding(2).Text(det.RazonLimitacion ?? "").FontSize(7);
                            }
                        });

                        contentCol.Item().PaddingBottom(10);
                    }
                });

                BuildProfessionalFooter(page, reporte.NombreEmpresa);
            });
        });

        return document.GeneratePdf();
    }

    // ====================================================================
    // REPORTE 4: SIP — Excel
    // ====================================================================

    /// <summary>Exporta el Reporte SIP para la plataforma CSS a Excel.</summary>
    public byte[] ExportarExcelSip(ReporteSipDto reporte)
    {
        if (!reporte.Empleados.Any())
            return Array.Empty<byte>();

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("SIP CSS");

        const int cols = 10;
        AplicarEstiloEncabezado(ws, "REPORTE SIP — CAJA DE SEGURO SOCIAL", reporte.NombreEmpresa, reporte.Ruc, reporte.Periodo, cols);
        ws.Cell("A5").Value = $"Generado: {reporte.FechaGeneracion:dd/MM/yyyy HH:mm}  |  {(reporte.Fuentes is { Count: > 0 } ? reporte.NumeroPlanilla : "N° Planilla: " + reporte.NumeroPlanilla)}";

        var hr = 7;
        if (reporte.Fuentes is { Count: > 0 })
        {
            // SIPE mensual: se lista qué entró en el mes antes de la tabla.
            ws.Cell(6, 1).Value = "Incluye: " + string.Join(" · ", reporte.Fuentes)
                + (reporte.TotalVacaciones > 0 ? $"  |  De los cuales vacaciones: {reporte.TotalVacaciones:N2}" : "");
            ws.Range(6, 1, 6, cols).Merge().Style.Font.Italic = true;
            ws.Row(6).Style.Alignment.WrapText = true;
            hr = 8;
        }
        ws.Cell(hr, 1).Value = "Cédula";
        ws.Cell(hr, 2).Value = "Nombre";
        ws.Cell(hr, 3).Value = "Sal. Bruto";
        ws.Cell(hr, 4).Value = "Base CSS";
        ws.Cell(hr, 5).Value = "CSS Empl.";
        ws.Cell(hr, 6).Value = "CSS Patron.";
        ws.Cell(hr, 7).Value = "SE Empl.";
        ws.Cell(hr, 8).Value = "SE Patron.";
        ws.Cell(hr, 9).Value = "Riesgo Prof.";
        ws.Cell(hr, 10).Value = "Total SIP";
        AplicarEstiloHeaderFila(ws, hr, cols);

        var row = hr + 1;
        foreach (var emp in reporte.Empleados)
        {
            ws.Cell(row, 1).Value = emp.Cedula;
            ws.Cell(row, 2).Value = emp.NombreCompleto;
            ws.Cell(row, 3).Value = emp.SalarioBruto;
            ws.Cell(row, 4).Value = emp.BaseCss;
            ws.Cell(row, 5).Value = emp.CssEmpleado;
            ws.Cell(row, 6).Value = emp.CssPatronal;
            ws.Cell(row, 7).Value = emp.SeEmpleado;
            ws.Cell(row, 8).Value = emp.SePatronal;
            ws.Cell(row, 9).Value = emp.RiesgoProfesional;
            ws.Cell(row, 10).Value = emp.TotalSip;
            ws.Range(row, 3, row, 10).Style.NumberFormat.Format = "#,##0.00";
            row++;
        }

        ws.Cell(row, 2).Value = "TOTALES";
        ws.Cell(row, 3).Value = reporte.Totales.TotalSalarios;
        ws.Cell(row, 4).Value = reporte.Totales.TotalBaseCss;
        ws.Cell(row, 5).Value = reporte.Totales.TotalCssEmpleado;
        ws.Cell(row, 6).Value = reporte.Totales.TotalCssPatronal;
        ws.Cell(row, 7).Value = reporte.Totales.TotalSeEmpleado;
        ws.Cell(row, 8).Value = reporte.Totales.TotalSePatronal;
        ws.Cell(row, 9).Value = reporte.Totales.TotalRiesgo;
        ws.Cell(row, 10).Value = reporte.Totales.GranTotalSip;
        AplicarEstiloTotales(ws, row, cols);
        ws.Range(row, 3, row, 10).Style.NumberFormat.Format = "#,##0.00";

        ws.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    // ====================================================================
    // Horas extra — control interno (Excel)
    // ====================================================================

    /// <summary>
    /// Dos hojas: el resumen por persona con lo que costó, y cada registro con
    /// la decisión del director. Vacío si el mes no tiene horas extra.
    /// </summary>
    public byte[] ExportarExcelHorasExtra(ReporteHorasExtraDto reporte)
    {
        if (!reporte.Empleados.Any())
            return Array.Empty<byte>();

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Resumen");

        const int cols = 10;
        AplicarEstiloEncabezado(ws, "HORAS EXTRA — CONTROL INTERNO", reporte.NombreEmpresa, reporte.Ruc, reporte.Periodo, cols);
        ws.Cell("A5").Value = $"Generado: {reporte.FechaGeneracion:dd/MM/yyyy HH:mm}  |  Cuotas patronales estimadas con CSS {reporte.TasaCssPatronal:0.##} %, SE {reporte.TasaSePatronal:0.##} % y el riesgo profesional de cada persona";

        var hr = 7;
        string[] titulos = { "Cédula", "Nombre", "Horas registradas", "Aprobadas", "Rechazadas", "Pendientes", "Monto aprobado", "Pagado en planilla", "Cuotas patronales", "Costo total" };
        for (var i = 0; i < titulos.Length; i++) ws.Cell(hr, i + 1).Value = titulos[i];
        AplicarEstiloHeaderFila(ws, hr, cols);

        var row = hr + 1;
        foreach (var e in reporte.Empleados)
        {
            ws.Cell(row, 1).Value = e.Cedula;
            ws.Cell(row, 2).Value = e.NombreCompleto;
            ws.Cell(row, 3).Value = e.HorasRegistradas;
            ws.Cell(row, 4).Value = e.HorasAprobadas;
            ws.Cell(row, 5).Value = e.HorasRechazadas;
            ws.Cell(row, 6).Value = e.HorasPendientes;
            ws.Cell(row, 7).Value = e.MontoAprobado;
            ws.Cell(row, 8).Value = e.MontoPagado;
            ws.Cell(row, 9).Value = e.CuotasPatronales;
            ws.Cell(row, 10).Value = e.MontoAprobado + e.CuotasPatronales;
            ws.Range(row, 3, row, 6).Style.NumberFormat.Format = "0.00";
            ws.Range(row, 7, row, 10).Style.NumberFormat.Format = "#,##0.00";
            row++;
        }

        var t = reporte.Totales;
        ws.Cell(row, 2).Value = "TOTALES";
        ws.Cell(row, 3).Value = t.HorasRegistradas;
        ws.Cell(row, 4).Value = t.HorasAprobadas;
        ws.Cell(row, 5).Value = t.HorasRechazadas;
        ws.Cell(row, 6).Value = t.HorasPendientes;
        ws.Cell(row, 7).Value = t.MontoAprobado;
        ws.Cell(row, 8).Value = t.MontoPagado;
        ws.Cell(row, 9).Value = t.CuotasPatronales;
        ws.Cell(row, 10).Value = t.CostoTotal;
        AplicarEstiloTotales(ws, row, cols);
        ws.Range(row, 3, row, 6).Style.NumberFormat.Format = "0.00";
        ws.Range(row, 7, row, 10).Style.NumberFormat.Format = "#,##0.00";

        if (reporte.PorTipo.Count > 0)
        {
            row += 2;
            ws.Cell(row, 2).Value = "Aprobado por tipo";
            ws.Cell(row, 2).Style.Font.Bold = true;
            row++;
            foreach (var tipo in reporte.PorTipo)
            {
                ws.Cell(row, 2).Value = tipo.Tipo;
                ws.Cell(row, 4).Value = tipo.HorasAprobadas;
                ws.Cell(row, 7).Value = tipo.MontoAprobado;
                ws.Cell(row, 4).Style.NumberFormat.Format = "0.00";
                ws.Cell(row, 7).Style.NumberFormat.Format = "#,##0.00";
                row++;
            }
        }
        ws.Columns().AdjustToContents();

        var det = workbook.Worksheets.Add("Detalle");
        const int colsDet = 9;
        AplicarEstiloEncabezado(det, "HORAS EXTRA — CADA REGISTRO", reporte.NombreEmpresa, reporte.Ruc, reporte.Periodo, colsDet);
        string[] titulosDet = { "Nombre", "Fecha", "Tipo", "Horario", "Horas", "Monto", "Estado", "Decidió", "Motivo / razón del rechazo" };
        var hrDet = 6;
        for (var i = 0; i < titulosDet.Length; i++) det.Cell(hrDet, i + 1).Value = titulosDet[i];
        AplicarEstiloHeaderFila(det, hrDet, colsDet);

        var r = hrDet + 1;
        foreach (var e in reporte.Empleados)
        {
            foreach (var reg in e.Registros)
            {
                det.Cell(r, 1).Value = e.NombreCompleto;
                det.Cell(r, 2).Value = reg.Fecha.ToString("dd/MM/yyyy");
                det.Cell(r, 3).Value = reg.Tipo;
                det.Cell(r, 4).Value = reg.Horario;
                det.Cell(r, 5).Value = reg.Horas;
                det.Cell(r, 6).Value = reg.Monto;
                det.Cell(r, 7).Value = reg.Estado;
                det.Cell(r, 8).Value = reg.DecididoPor ?? "";
                det.Cell(r, 9).Value = reg.Estado == "Rechazada" && !string.IsNullOrWhiteSpace(reg.MotivoRechazo)
                    ? $"Rechazo: {reg.MotivoRechazo}"
                    : reg.Motivo;
                det.Cell(r, 5).Style.NumberFormat.Format = "0.00";
                det.Cell(r, 6).Style.NumberFormat.Format = "#,##0.00";
                r++;
            }
        }
        det.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    // ====================================================================
    // REPORTE 4: SIP — PDF
    // ====================================================================

    /// <summary>Exporta el Reporte SIP para la CSS a PDF.</summary>
    public byte[] ExportarPdfSip(ReporteSipDto reporte)
    {
        if (!reporte.Empleados.Any())
            return Array.Empty<byte>();

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter.Landscape());
                page.Margin(1, Unit.Centimetre);

                page.Header().Column(col =>
                {
                    col.Item().Height(3).Background(PdfTheme.PrimaryDark);
                    col.Item().PaddingTop(4).Text(reporte.NombreEmpresa).FontSize(14).Bold();
                    col.Item().Text($"RUC: {reporte.Ruc}").FontSize(9);
                    col.Item().Text($"REPORTE SIP — CAJA DE SEGURO SOCIAL — {reporte.NumeroPlanilla}").FontSize(12).Bold();
                    col.Item().Text($"Período: {reporte.Periodo}  |  Generado: {reporte.FechaGeneracion:dd/MM/yyyy HH:mm}").FontSize(9);
                    if (reporte.Fuentes is { Count: > 0 })
                    {
                        col.Item().PaddingTop(2).Text("Incluye: " + string.Join(" · ", reporte.Fuentes)).FontSize(8).Italic();
                        if (reporte.TotalVacaciones > 0)
                            col.Item().Text($"De los cuales vacaciones: B/.{reporte.TotalVacaciones:N2}").FontSize(8).Italic();
                    }
                    col.Item().PaddingBottom(8);
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(1.5f); // Cédula
                        cols.RelativeColumn(3);    // Nombre
                        cols.RelativeColumn(2);    // Bruto
                        cols.RelativeColumn(2);    // Base CSS
                        cols.RelativeColumn(2);    // CSS Emp
                        cols.RelativeColumn(2);    // CSS Pat
                        cols.RelativeColumn(1.8f); // SE Emp
                        cols.RelativeColumn(1.8f); // SE Pat
                        cols.RelativeColumn(1.8f); // Riesgo
                        cols.RelativeColumn(2);    // Total SIP
                    });

                    table.Header(header =>
                    {
                        var bg = Colors.Grey.Lighten2;
                        header.Cell().Background(bg).Padding(4).Text("Cédula").Bold().FontSize(8);
                        header.Cell().Background(bg).Padding(4).Text("Nombre").Bold().FontSize(8);
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("Sal. Bruto").Bold().FontSize(8);
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("Base CSS").Bold().FontSize(8);
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("CSS Emp.").Bold().FontSize(8);
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("CSS Pat.").Bold().FontSize(8);
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("SE Emp.").Bold().FontSize(8);
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("SE Pat.").Bold().FontSize(8);
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("Riesgo").Bold().FontSize(8);
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("Total SIP").Bold().FontSize(8);
                    });

                    foreach (var emp in reporte.Empleados)
                    {
                        table.Cell().Padding(3).Text(emp.Cedula).FontSize(8);
                        table.Cell().Padding(3).Text(emp.NombreCompleto).FontSize(8);
                        table.Cell().Padding(3).AlignRight().Text($"B/.{emp.SalarioBruto:N2}").FontSize(8);
                        table.Cell().Padding(3).AlignRight().Text($"B/.{emp.BaseCss:N2}").FontSize(8);
                        table.Cell().Padding(3).AlignRight().Text($"B/.{emp.CssEmpleado:N2}").FontSize(8);
                        table.Cell().Padding(3).AlignRight().Text($"B/.{emp.CssPatronal:N2}").FontSize(8);
                        table.Cell().Padding(3).AlignRight().Text($"B/.{emp.SeEmpleado:N2}").FontSize(8);
                        table.Cell().Padding(3).AlignRight().Text($"B/.{emp.SePatronal:N2}").FontSize(8);
                        table.Cell().Padding(3).AlignRight().Text($"B/.{emp.RiesgoProfesional:N2}").FontSize(8);
                        table.Cell().Padding(3).AlignRight().Text($"B/.{emp.TotalSip:N2}").Bold().FontSize(8);
                    }

                    var totBg = Colors.Yellow.Lighten3;
                    table.Cell().Background(totBg).Padding(3).Text("").FontSize(8);
                    table.Cell().Background(totBg).Padding(3).Text("TOTALES").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalSalarios:N2}").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalBaseCss:N2}").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalCssEmpleado:N2}").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalCssPatronal:N2}").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalSeEmpleado:N2}").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalSePatronal:N2}").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalRiesgo:N2}").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.GranTotalSip:N2}").Bold().FontSize(8);
                });

                BuildProfessionalFooter(page, reporte.NombreEmpresa);
            });
        });

        return document.GeneratePdf();
    }

    // ====================================================================
    // REPORTE 5: Comprobantes de Pago — PDF (una página por empleado)
    // ====================================================================

    /// <summary>
    /// Exporta los Comprobantes de Pago a PDF.
    /// Genera una página por empleado en formato Letter Portrait.
    /// Layout: encabezado empresa | datos empleado | tabla ingresos/deducciones | neto a recibir | décimo referencial.
    /// </summary>
    public byte[] ExportarPdfComprobantes(ReporteComprobantesDto reporte)
    {
        if (!reporte.Comprobantes.Any())
            return Array.Empty<byte>();

        var document = Document.Create(container =>
        {
            foreach (var comp in reporte.Comprobantes)
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.Letter);
                    page.Margin(1.5f, Unit.Centimetre);

                    // ----------------------------------------
                    // Encabezado empresa
                    // ----------------------------------------
                    page.Header().Column(col =>
                    {
                        col.Item().Height(4).Background(PdfTheme.PrimaryDark);
                        col.Item().PaddingTop(4).Row(row =>
                        {
                            row.RelativeItem().Column(c =>
                            {
                                c.Item().Text(reporte.NombreEmpresa).FontSize(14).Bold();
                                c.Item().Text($"RUC: {reporte.Ruc}").FontSize(9);
                            });
                            row.ConstantItem(190).Background(PdfTheme.DarkBg).Padding(6).AlignRight().Column(c =>
                            {
                                var tituloComprobante = reporte.EsSinDeducciones
                                    ? "COMPROBANTE DE PAGO\nSIN DEDUCCIONES LEGALES"
                                    : "COMPROBANTE DE PAGO";
                                c.Item().Text(tituloComprobante).FontSize(12).Bold().FontColor("#ffffff");
                                c.Item().Text($"N° Planilla: {reporte.NumeroPlanilla}").FontSize(9).FontColor("#dbeafe");
                                c.Item().Text($"Período: {reporte.Periodo}").FontSize(9).FontColor("#dbeafe");
                                c.Item().Text($"Fecha Pago: {reporte.FechaPago:dd/MM/yyyy}").FontSize(9).Bold().FontColor("#ffffff");
                            });
                        });

                        col.Item().PaddingBottom(6);
                    });

                    // ----------------------------------------
                    // Contenido: datos empleado + tabla
                    // ----------------------------------------
                    page.Content().Column(content =>
                    {
                        // Datos del empleado
                        content.Item().Background("#e8f5e9").BorderLeft(3).BorderColor(PdfTheme.PrimaryDark).Padding(8).Row(row =>
                        {
                            row.RelativeItem(2).Column(c =>
                            {
                                c.Item().Text(comp.NombreCompleto).FontSize(13).Bold();
                                c.Item().Text($"Cédula: {comp.Cedula}").FontSize(10).FontColor("#64748b");
                            });
                            row.RelativeItem(1).Column(c =>
                            {
                                c.Item().Text($"Cargo: {comp.Cargo ?? "N/A"}").FontSize(9);
                                c.Item().Text($"Depto.: {comp.Departamento ?? "N/A"}").FontSize(9);
                            });
                            if (comp.TuvoLimitacion)
                            {
                                row.ConstantItem(120).AlignRight()
                                    .Text("APLICÓ LÍMITE SAL. MÍNIMO")
                                    .FontColor(Colors.Orange.Darken2).Bold().FontSize(8);
                            }
                        });

                        content.Item().PaddingTop(12);

                        // Tabla ingresos | deducciones en dos columnas
                        content.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(3); // Concepto ingreso
                                cols.RelativeColumn(2); // Monto ingreso
                                cols.RelativeColumn(3); // Concepto deducción
                                cols.RelativeColumn(2); // Monto deducción
                            });

                            // Encabezado de tabla
                            table.Header(header =>
                            {
                                header.Cell().ColumnSpan(2).Background(PdfTheme.IngresoHeader)
                                    .Padding(5).AlignCenter().Text("INGRESOS").Bold().FontSize(10).FontColor("#ffffff");
                                header.Cell().ColumnSpan(2).Background(PdfTheme.DeduccionHeader)
                                    .Padding(5).AlignCenter().Text("DEDUCCIONES").Bold().FontSize(10).FontColor("#ffffff");
                            });

                            // Salario base
                            table.Cell().Padding(4).Text("Salario Base").FontSize(9);
                            table.Cell().Padding(4).AlignRight().Text($"B/.{comp.SalarioBase:N2}").FontSize(9);
                            table.Cell().Padding(4).Text("CSS (9.75%)").FontSize(9);
                            table.Cell().Padding(4).AlignRight().Text($"B/.{comp.CssEmpleado:N2}").FontSize(9);

                            // Horas dominicales (si aplica)
                            if (comp.PagoHorasDomingo > 0)
                            {
                                table.Cell().Padding(4).Text("Recargo Domingo (+50%)").FontSize(9);
                                table.Cell().Padding(4).AlignRight().Text($"B/.{comp.PagoHorasDomingo:N2}").FontSize(9);
                            }
                            else
                            {
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text("").FontSize(9);
                            }
                            table.Cell().Padding(4).Text("Seg. Educativo (1.25%)").FontSize(9);
                            table.Cell().Padding(4).AlignRight().Text($"B/.{comp.SeEmpleado:N2}").FontSize(9);

                            // Horas feriado (si aplica)
                            if (comp.PagoHorasFeriado > 0)
                            {
                                table.Cell().Padding(4).Text("Recargo Feriado (+150%)").FontSize(9);
                                table.Cell().Padding(4).AlignRight().Text($"B/.{comp.PagoHorasFeriado:N2}").FontSize(9);
                            }
                            else
                            {
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text("").FontSize(9);
                            }
                            // ISR (si aplica)
                            if (comp.Isr > 0)
                            {
                                table.Cell().Padding(4).Text("I.S.R. (Imp. Renta)").FontSize(9);
                                table.Cell().Padding(4).AlignRight().Text($"B/.{comp.Isr:N2}").FontSize(9);
                            }
                            else
                            {
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text("").FontSize(9);
                            }

                            // Horas extra (si aplica)
                            if (comp.PagoHorasExtra > 0)
                            {
                                table.Cell().Padding(4).Text("Pago Horas Extra").FontSize(9);
                                table.Cell().Padding(4).AlignRight().Text($"B/.{comp.PagoHorasExtra:N2}").FontSize(9);
                            }
                            else
                            {
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text("").FontSize(9);
                            }
                            // Pensión Alimenticia (si aplica)
                            if (comp.PensionAlimenticia > 0)
                            {
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text("Pensión Alimenticia").FontSize(9);
                                table.Cell().Padding(4).AlignRight().Text($"B/.{comp.PensionAlimenticia:N2}").FontSize(9);
                            }

                            // Embargos (si aplica)
                            if (comp.Embargos > 0)
                            {
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text("Embargos").FontSize(9);
                                table.Cell().Padding(4).AlignRight().Text($"B/.{comp.Embargos:N2}").FontSize(9);
                            }

                            // Deducciones Voluntarias (si aplica)
                            if (comp.DeduccionesVoluntarias > 0)
                            {
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text("Deducciones Voluntarias").FontSize(9);
                                table.Cell().Padding(4).AlignRight().Text($"B/.{comp.DeduccionesVoluntarias:N2}").FontSize(9);
                            }

                            // Primera deducción acreedor (si aplica)
                            var primeraDeduccion = comp.DeduccionesAcreedores.FirstOrDefault();
                            if (primeraDeduccion != null)
                            {
                                table.Cell().Padding(4).Text($"{primeraDeduccion.NombreAcreedor}").FontSize(9);
                                table.Cell().Padding(4).AlignRight().Text($"B/.{primeraDeduccion.Monto:N2}").FontSize(9);
                            }
                            else
                            {
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text("").FontSize(9);
                            }

                            // Acreedores adicionales (desde el segundo en adelante)
                            foreach (var ded in comp.DeduccionesAcreedores.Skip(1))
                            {
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text("").FontSize(9);
                                table.Cell().Padding(4).Text($"{ded.NombreAcreedor}").FontSize(9);
                                table.Cell().Padding(4).AlignRight().Text($"B/.{ded.Monto:N2}").FontSize(9);
                            }

                            // Separador totales
                            table.Cell().ColumnSpan(2).LineHorizontal(1).LineColor(Colors.Grey.Medium);
                            table.Cell().ColumnSpan(2).LineHorizontal(1).LineColor(Colors.Grey.Medium);

                            // Total ingresos | Total deducciones
                            table.Cell().Background(PdfTheme.IngresoBg).Padding(4)
                                .Text("TOTAL INGRESOS").Bold().FontSize(9);
                            table.Cell().Background(PdfTheme.IngresoBg).Padding(4).AlignRight()
                                .Text($"B/.{comp.SalarioBruto:N2}").Bold().FontSize(9);
                            table.Cell().Background(PdfTheme.DeduccionBg).Padding(4)
                                .Text("TOTAL DEDUCCIONES").Bold().FontSize(9);
                            table.Cell().Background(PdfTheme.DeduccionBg).Padding(4).AlignRight()
                                .Text($"B/.{comp.TotalDeducciones:N2}").Bold().FontSize(9);
                        });

                        content.Item().PaddingTop(12);

                        // Neto a recibir destacado
                        content.Item().Background(PdfTheme.DarkBg).Padding(12).Row(row =>
                        {
                            row.RelativeItem().Text(t =>
                            {
                                t.Span("NETO A RECIBIR:").FontSize(14).Bold().FontColor("#ffffff");
                            });
                            row.ConstantItem(220).AlignRight().Text(t =>
                            {
                                t.Span("B/.").FontSize(14).Bold().FontColor(PdfTheme.PrimaryMedium);
                                t.Span($"{comp.SalarioNeto:N2}").FontSize(18).Bold().FontColor("#ffffff");
                            });
                        });

                        content.Item().PaddingTop(8);

                        // Reserva décimo referencial
                        content.Item().Background("#f0fdf4").Padding(6).Row(row =>
                        {
                            row.RelativeItem().Column(c =>
                            {
                                c.Item().Text("Provisión Décimo Tercer Mes (referencial):").FontSize(9).Italic();
                                c.Item().Text("[referencial - no deducción]").FontSize(7).FontColor(PdfTheme.PrimaryMedium);
                            });
                            row.ConstantItem(120).AlignRight().Text($"B/.{comp.ReservaDecimo:N2}").FontSize(9).Italic().FontColor(PdfTheme.PrimaryMedium);
                        });

                        content.Item().PaddingTop(24);

                        // Línea de firma
                        content.Item().Row(row =>
                        {
                            row.RelativeItem().Column(c =>
                            {
                                c.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Medium);
                                c.Item().AlignCenter().Text("Firma del Empleado").FontSize(8);
                            });
                            row.ConstantItem(40);
                            row.RelativeItem().Column(c =>
                            {
                                c.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Medium);
                                c.Item().AlignCenter().Text("Firma RRHH").FontSize(8);
                            });
                        });
                    });

                    BuildProfessionalFooter(page, reporte.NombreEmpresa);
                });
            }
        });

        return document.GeneratePdf();
    }

    // ====================================================================
    // REPORTE 5: Comprobantes de Pago — PDF Compacto (Formato Banco 2×2)
    // Layout por página Letter: 2 empleados verticalmente,
    // cada uno con original + copia lado a lado separados por línea de corte.
    // ====================================================================

    /// <summary>
    /// Exporta los Comprobantes a PDF en formato compacto: 2 empleados por página Letter.
    /// Cada empleado ocupa una mitad de la página con original y copia lado a lado.
    /// Ideal para entrega física en empresas que imprimen recibos de sueldo en papel.
    /// </summary>
    public byte[] ExportarPdfComprobantesCompactos(ReporteComprobantesDto reporte)
    {
        if (!reporte.Comprobantes.Any())
            return Array.Empty<byte>();

        var document = Document.Create(container =>
        {
            // Agrupar comprobantes en pares: primero + segundo (puede ser null si es impar)
            var pares = reporte.Comprobantes
                .Select((c, i) => (c, i))
                .GroupBy(x => x.i / 2)
                .Select(g => (
                    primero: g.First().c,
                    segundo: g.Count() > 1 ? (ComprobanteEmpleado?)g.Last().c : null
                )).ToList();

            foreach (var par in pares)
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.Letter);
                    page.Margin(8, Unit.Millimetre);
                    page.DefaultTextStyle(x => x.FontSize(6));

                    page.Content().Column(col =>
                    {
                        // Mitad superior: Empleado 1 — original y copia lado a lado
                        col.Item().Height(119, Unit.Millimetre).Row(row =>
                        {
                            row.RelativeItem().Element(c => RenderSlipCompacto(c, par.primero, "ORIGINAL", reporte));
                            row.ConstantItem(1).Background("#cccccc");
                            row.RelativeItem().Element(c => RenderSlipCompacto(c, par.primero, "COPIA", reporte));
                        });

                        // Línea de corte horizontal entre los dos empleados
                        col.Item().PaddingVertical(2).Row(row =>
                        {
                            row.RelativeItem().BorderBottom(0.5f).BorderColor("#999999").Element(c =>
                                c.AlignCenter().Text("- - - - - - - - - - - - cortar aqui - - - - - - - - - - - -")
                                    .FontSize(5).FontColor("#999999").Italic());
                        });

                        // Mitad inferior: Empleado 2 (o espacio vacío si la planilla tiene número impar)
                        col.Item().Height(119, Unit.Millimetre).Row(row =>
                        {
                            if (par.segundo != null)
                            {
                                row.RelativeItem().Element(c => RenderSlipCompacto(c, par.segundo, "ORIGINAL", reporte));
                                row.ConstantItem(1).Background("#cccccc");
                                row.RelativeItem().Element(c => RenderSlipCompacto(c, par.segundo, "COPIA", reporte));
                            }
                            else
                            {
                                // Mitad inferior vacía cuando hay número impar de empleados
                                row.RelativeItem().AlignCenter().AlignMiddle()
                                    .Text("").FontSize(12).FontColor("#cccccc");
                            }
                        });
                    });

                    BuildProfessionalFooter(page, reporte.NombreEmpresa);
                });
            }
        });

        return document.GeneratePdf();
    }

    /// <summary>
    /// Renderiza un slip individual (original o copia) dentro del formato compacto.
    /// Incluye encabezado empresa, datos del empleado, tabla de ingresos/deducciones,
    /// neto a recibir y líneas de firma.
    /// </summary>
    private static void RenderSlipCompacto(IContainer container, ComprobanteEmpleado comp, string tipo, ReporteComprobantesDto reporte)
    {
        container.Padding(4).Column(col =>
        {
            // Barra de acento superior
            col.Item().Height(2).Background(PdfTheme.PrimaryDark);

            // Encabezado: nombre empresa a la izquierda, período a la derecha
            col.Item().PaddingTop(2).Row(row =>
            {
                row.RelativeItem().Text(reporte.NombreEmpresa ?? "Empresa").FontSize(6.5f).Bold().FontColor(PdfTheme.PrimaryMedium);
                row.RelativeItem().AlignRight().Text(reporte.Periodo).FontSize(5);
            });
            var tituloSlip = reporte.EsSinDeducciones ? "COMPROBANTE DE PAGO — SIN DED. LEGALES" : "COMPROBANTE DE PAGO";
            col.Item().Background(PdfTheme.DarkBg).PaddingVertical(1).AlignCenter()
                .Text(tituloSlip).FontSize(5).Bold().FontColor("#ffffff");
            col.Item().PaddingBottom(2);

            // Datos del empleado con fondo verde suave
            col.Item().Background("#e8f5e9").BorderLeft(1.5f).BorderColor(PdfTheme.PrimaryDark).Padding(2).Column(emp =>
            {
                emp.Item().Row(r =>
                {
                    r.RelativeItem().Text(comp.NombreCompleto).FontSize(7).Bold();
                    r.ConstantItem(40).AlignRight().Text(comp.Cedula ?? "").FontSize(5);
                });
                emp.Item().Row(r =>
                {
                    r.RelativeItem().Text($"{comp.Cargo ?? ""} / {comp.Departamento ?? ""}").FontSize(5);
                });
            });

            col.Item().PaddingTop(2);

            // Tabla de ingresos (izquierda) y deducciones (derecha) en 4 columnas
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn(4); // Concepto ingreso
                    cols.RelativeColumn(2); // Monto ingreso
                    cols.RelativeColumn(4); // Concepto deducción
                    cols.RelativeColumn(2); // Monto deducción
                });

                // Encabezados de columna
                static IContainer IngresoHeaderCell(IContainer c) =>
                    c.Background(PdfTheme.IngresoBg).BorderBottom(0.3f).BorderColor(PdfTheme.IngresoHeader).PaddingVertical(1).PaddingHorizontal(1);
                static IContainer DeduccionHeaderCell(IContainer c) =>
                    c.Background(PdfTheme.DeduccionBg).BorderBottom(0.3f).BorderColor(PdfTheme.DeduccionHeader).PaddingVertical(1).PaddingLeft(5).PaddingRight(1);

                table.Cell().Element(IngresoHeaderCell).Text("INGRESO").FontSize(5).Bold().FontColor(PdfTheme.IngresoText);
                table.Cell().Element(IngresoHeaderCell).AlignRight().Text("MONTO").FontSize(5).Bold().FontColor(PdfTheme.IngresoText);
                table.Cell().Element(DeduccionHeaderCell).Text("DEDUCCIÓN").FontSize(5).Bold().FontColor(PdfTheme.DeduccionText);
                table.Cell().Element(DeduccionHeaderCell).AlignRight().Text("MONTO").FontSize(5).Bold().FontColor(PdfTheme.DeduccionText);

                // Fila 1: Salario Base | CSS 9.75%
                table.Cell().Text("Salario Base").FontSize(5.5f);
                table.Cell().AlignRight().Text($"{comp.SalarioBase:N2}").FontSize(5.5f);
                table.Cell().PaddingLeft(5).Text("CSS 9.75%").FontSize(5.5f);
                table.Cell().AlignRight().Text($"{comp.CssEmpleado:N2}").FontSize(5.5f);

                // Fila 2: Recargo Domingo (si aplica) | Seg. Educativo
                table.Cell().Text(comp.PagoHorasDomingo > 0 ? "Rec. Domingo" : "").FontSize(5.5f);
                table.Cell().AlignRight().Text(comp.PagoHorasDomingo > 0 ? $"{comp.PagoHorasDomingo:N2}" : "").FontSize(5.5f);
                table.Cell().PaddingLeft(5).Text("Seg. Edu. 1.25%").FontSize(5.5f);
                table.Cell().AlignRight().Text($"{comp.SeEmpleado:N2}").FontSize(5.5f);

                // Fila 3: Recargo Feriado (si aplica) | ISR (si aplica)
                if (comp.PagoHorasFeriado > 0 || comp.Isr > 0)
                {
                    table.Cell().Text(comp.PagoHorasFeriado > 0 ? "Rec. Feriado" : "").FontSize(5.5f);
                    table.Cell().AlignRight().Text(comp.PagoHorasFeriado > 0 ? $"{comp.PagoHorasFeriado:N2}" : "").FontSize(5.5f);
                    table.Cell().PaddingLeft(5).Text(comp.Isr > 0 ? "ISR" : "").FontSize(5.5f);
                    table.Cell().AlignRight().Text(comp.Isr > 0 ? $"{comp.Isr:N2}" : "").FontSize(5.5f);
                }

                // Fila 4: Horas Extra (si aplica)
                if (comp.PagoHorasExtra > 0)
                {
                    table.Cell().Text("Horas Extra").FontSize(5.5f);
                    table.Cell().AlignRight().Text($"{comp.PagoHorasExtra:N2}").FontSize(5.5f);
                    table.Cell().PaddingLeft(5).Text("").FontSize(5.5f);
                    table.Cell().Text("").FontSize(5.5f);
                }

                // Pensión Alimenticia, Embargos, Voluntarias
                if (comp.PensionAlimenticia > 0)
                {
                    table.Cell().Text("").FontSize(5.5f);
                    table.Cell().Text("").FontSize(5.5f);
                    table.Cell().PaddingLeft(5).Text("P. Alimenticia").FontSize(5.5f);
                    table.Cell().AlignRight().Text($"{comp.PensionAlimenticia:N2}").FontSize(5.5f);
                }
                if (comp.Embargos > 0)
                {
                    table.Cell().Text("").FontSize(5.5f);
                    table.Cell().Text("").FontSize(5.5f);
                    table.Cell().PaddingLeft(5).Text("Embargos").FontSize(5.5f);
                    table.Cell().AlignRight().Text($"{comp.Embargos:N2}").FontSize(5.5f);
                }
                if (comp.DeduccionesVoluntarias > 0)
                {
                    table.Cell().Text("").FontSize(5.5f);
                    table.Cell().Text("").FontSize(5.5f);
                    table.Cell().PaddingLeft(5).Text("Ded. Voluntarias").FontSize(5.5f);
                    table.Cell().AlignRight().Text($"{comp.DeduccionesVoluntarias:N2}").FontSize(5.5f);
                }

                // Acreedores (hasta 3, para no desbordar el espacio disponible)
                var acreedoresConMonto = comp.DeduccionesAcreedores.Where(d => d.Monto > 0).ToList();
                foreach (var ded in acreedoresConMonto.Take(3))
                {
                    table.Cell().Text("").FontSize(5.5f);
                    table.Cell().Text("").FontSize(5.5f);
                    table.Cell().PaddingLeft(5).Text(ded.NombreAcreedor).FontSize(5.5f);
                    table.Cell().AlignRight().Text($"{ded.Monto:N2}").FontSize(5.5f);
                }
                // Indicador de truncamiento si hay más de 3 acreedores
                if (acreedoresConMonto.Count > 3)
                {
                    var extras = acreedoresConMonto.Count - 3;
                    var montoTruncado = acreedoresConMonto.Skip(3).Sum(d => d.Monto);
                    table.Cell().Text("").FontSize(5.5f);
                    table.Cell().Text("").FontSize(5.5f);
                    table.Cell().PaddingLeft(5).Text($"+ {extras} más (B/.{montoTruncado:N2})").FontSize(5f).Italic().FontColor("#f59e0b");
                    table.Cell().Text("").FontSize(5.5f);
                }

                // Fila de totales con borde superior
                static IContainer TotalCell(IContainer c) =>
                    c.BorderTop(0.5f).BorderColor("#333333").PaddingTop(1);

                table.Cell().Element(TotalCell).Text("TOTAL INGRESOS").FontSize(5.5f).Bold();
                table.Cell().Element(TotalCell).AlignRight().Text($"{comp.SalarioBruto:N2}").FontSize(5.5f).Bold();
                table.Cell().Element(TotalCell).PaddingLeft(5).Text("TOTAL DEDUCCIONES").FontSize(5.5f).Bold();
                table.Cell().Element(TotalCell).AlignRight().Text($"{comp.TotalDeducciones:N2}").FontSize(5.5f).Bold();
            });

            col.Item().PaddingTop(2);

            // Neto a recibir con fondo oscuro
            col.Item().Background(PdfTheme.DarkBg).Padding(3).AlignCenter()
                .Text($"NETO A RECIBIR: B/. {comp.SalarioNeto:N2}")
                .FontSize(8.5f).Bold().FontColor("#ffffff");

            col.Item().PaddingTop(8);

            // Líneas de firma
            col.Item().Row(row =>
            {
                row.RelativeItem().Column(c =>
                {
                    c.Item().Height(12).AlignBottom().BorderBottom(0.5f).BorderColor("#333333").PaddingBottom(1);
                    c.Item().AlignCenter().Text("Firma Empleado").FontSize(4.5f);
                });
                row.ConstantItem(5);
                row.RelativeItem().Column(c =>
                {
                    c.Item().Height(12).AlignBottom().BorderBottom(0.5f).BorderColor("#333333").PaddingBottom(1);
                    c.Item().AlignCenter().Text("Recursos Humanos").FontSize(4.5f);
                });
            });

            // Etiqueta ORIGINAL / COPIA diferenciada por color
            var badgeBg = tipo == "ORIGINAL" ? PdfTheme.PrimaryDark : "#94a3b8";
            col.Item().PaddingTop(2).AlignRight()
                .Background(badgeBg).Padding(1)
                .Text(tipo).FontSize(4.5f).Bold().FontColor("#ffffff");
        });
    }

    // ====================================================================
    // REPORTE 6: Desglose Décimo Tercer Mes — Excel (DEV-171)
    // ====================================================================

    public byte[] ExportarExcelDesgloseDecimo(ReporteDesgloseDecimoDto reporte)
    {
        if (!reporte.Empleados.Any())
            return Array.Empty<byte>();

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Desglose Décimo");

        const int cols = 9;
        AplicarEstiloEncabezado(ws, $"DÉCIMO TERCER MES — PARTIDA {reporte.Partida} — {reporte.Estado}", reporte.NombreEmpresa, reporte.Ruc, reporte.Periodo, cols);
        ws.Cell("A5").Value = $"Generado: {DateTimeHelper.NowPanama():dd/MM/yyyy HH:mm}  |  N° Décimo: {reporte.NumeroDecimo}  |  Fecha de Pago: {reporte.FechaPago:dd/MM/yyyy}";

        var hr = 7;
        ws.Cell(hr, 1).Value = "Cédula";
        ws.Cell(hr, 2).Value = "Nombre";
        ws.Cell(hr, 3).Value = "Total Devengado";
        ws.Cell(hr, 4).Value = "Monto Décimo";
        ws.Cell(hr, 5).Value = "CSS 7.25%";
        ws.Cell(hr, 6).Value = "SE 1.25%";
        ws.Cell(hr, 7).Value = "ISR";
        ws.Cell(hr, 8).Value = "Total Deduc.";
        ws.Cell(hr, 9).Value = "Neto a Pagar";
        AplicarEstiloHeaderFila(ws, hr, cols);

        var row = hr + 1;
        foreach (var emp in reporte.Empleados)
        {
            ws.Cell(row, 1).Value = emp.Cedula;
            ws.Cell(row, 2).Value = emp.NombreCompleto;
            ws.Cell(row, 3).Value = emp.TotalDevengado;
            ws.Cell(row, 4).Value = emp.MontoDecimo;
            ws.Cell(row, 5).Value = emp.CssEmpleado;
            ws.Cell(row, 6).Value = emp.SeEmpleado;
            ws.Cell(row, 7).Value = emp.ISR;
            ws.Cell(row, 8).Value = emp.TotalDeducciones;
            ws.Cell(row, 9).Value = emp.NetoPago;
            ws.Range(row, 3, row, 9).Style.NumberFormat.Format = "#,##0.00";
            row++;

            // Sub-tabla: desglose por período de pago
            if (emp.Periodos.Count > 0)
            {
                ws.Cell(row, 2).Value = "  N° Planilla";
                ws.Cell(row, 3).Value = "Desde";
                ws.Cell(row, 4).Value = "Hasta";
                ws.Cell(row, 5).Value = "Tipo";
                ws.Cell(row, 6).Value = "Bruto";
                var hdr = ws.Range(row, 2, row, 6);
                hdr.Style.Font.Bold = true;
                hdr.Style.Font.FontSize = 8;
                hdr.Style.Fill.BackgroundColor = XLColor.LightCyan;
                row++;

                foreach (var p in emp.Periodos)
                {
                    ws.Cell(row, 2).Value = $"    {p.NumeroPlanilla}";
                    ws.Cell(row, 3).Value = p.PeriodoDesde.ToString("dd/MM/yyyy");
                    ws.Cell(row, 4).Value = p.PeriodoHasta.ToString("dd/MM/yyyy");
                    ws.Cell(row, 5).Value = p.TipoPeriodo;
                    ws.Cell(row, 6).Value = p.SalarioBruto;
                    ws.Range(row, 2, row, 6).Style.Font.FontSize = 8;
                    ws.Cell(row, 2).Style.Font.Italic = true;
                    ws.Cell(row, 6).Style.NumberFormat.Format = "#,##0.00";
                    ws.Cell(row, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                    row++;
                }
            }
        }

        ws.Cell(row, 2).Value = "TOTALES";
        ws.Cell(row, 3).Value = reporte.Totales.TotalDevengado;
        ws.Cell(row, 4).Value = reporte.Totales.TotalDecimo;
        ws.Cell(row, 5).Value = reporte.Totales.TotalCss;
        ws.Cell(row, 6).Value = reporte.Totales.TotalSe;
        ws.Cell(row, 7).Value = reporte.Totales.TotalIsr;
        ws.Cell(row, 8).Value = reporte.Totales.TotalDeducciones;
        ws.Cell(row, 9).Value = reporte.Totales.TotalNeto;
        AplicarEstiloTotales(ws, row, cols);
        ws.Range(row, 3, row, 9).Style.NumberFormat.Format = "#,##0.00";

        ws.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    // ====================================================================
    // REPORTE 6: Desglose Décimo Tercer Mes — PDF (DEV-171)
    // ====================================================================

    public byte[] ExportarPdfDesgloseDecimo(ReporteDesgloseDecimoDto reporte)
    {
        if (!reporte.Empleados.Any())
            return Array.Empty<byte>();

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter.Landscape());
                page.Margin(1, Unit.Centimetre);

                page.Header().Column(col =>
                {
                    col.Item().Height(4).Background(PdfTheme.PrimaryDark);
                    col.Item().PaddingTop(4).Text(reporte.NombreEmpresa).FontSize(14).Bold();
                    col.Item().Text($"RUC: {reporte.Ruc}").FontSize(9);
                    col.Item().Text($"DÉCIMO TERCER MES — PARTIDA {reporte.Partida} — {reporte.NumeroDecimo} — {reporte.Periodo} — {reporte.Estado}").FontSize(11).Bold();
                    col.Item().Background("#f1f5f9").Padding(4).Row(infoRow =>
                    {
                        infoRow.RelativeItem().Text($"N° Décimo: {reporte.NumeroDecimo}").FontSize(8);
                        infoRow.RelativeItem().AlignCenter().Text($"Período: {reporte.Periodo}").FontSize(8);
                        infoRow.RelativeItem().AlignRight().Text($"Fecha de Pago: {reporte.FechaPago:dd/MM/yyyy}").FontSize(8);
                    });
                    col.Item().PaddingBottom(6);
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(1.5f); // Cédula
                        cols.RelativeColumn(3f);   // Nombre
                        cols.RelativeColumn(2f);   // Devengado
                        cols.RelativeColumn(2f);   // Décimo
                        cols.RelativeColumn(1.8f); // CSS 7.25%
                        cols.RelativeColumn(1.5f); // SE
                        cols.RelativeColumn(1.5f); // ISR
                        cols.RelativeColumn(2f);   // Neto
                    });

                    table.Header(header =>
                    {
                        var bg = PdfTheme.PrimaryDark;
                        header.Cell().Background(bg).Padding(4).Text("Cédula").Bold().FontSize(8).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(4).Text("Nombre").Bold().FontSize(8).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("Devengado").Bold().FontSize(8).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("Décimo").Bold().FontSize(8).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("CSS 7.25%").Bold().FontSize(8).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("SE 1.25%").Bold().FontSize(8).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("ISR").Bold().FontSize(8).FontColor("#ffffff");
                        header.Cell().Background(bg).Padding(4).AlignRight().Text("Neto").Bold().FontSize(8).FontColor("#ffffff");
                    });

                    var altRow = 0;
                    foreach (var emp in reporte.Empleados)
                    {
                        var rowBg = (altRow++ % 2 == 0) ? "#ffffff" : "#f8fafc";
                        table.Cell().Background(rowBg).Padding(3).Text(emp.Cedula).FontSize(8);
                        table.Cell().Background(rowBg).Padding(3).Text(emp.NombreCompleto).FontSize(8);
                        table.Cell().Background(rowBg).Padding(3).AlignRight().Text($"B/.{emp.TotalDevengado:N2}").FontSize(8);
                        table.Cell().Background(rowBg).Padding(3).AlignRight().Text($"B/.{emp.MontoDecimo:N2}").FontSize(8);
                        table.Cell().Background(rowBg).Padding(3).AlignRight().Text($"B/.{emp.CssEmpleado:N2}").FontSize(8);
                        table.Cell().Background(rowBg).Padding(3).AlignRight().Text(emp.SeEmpleado > 0 ? $"B/.{emp.SeEmpleado:N2}" : "").FontSize(8);
                        table.Cell().Background(rowBg).Padding(3).AlignRight().Text(emp.ISR > 0 ? $"B/.{emp.ISR:N2}" : "").FontSize(8);
                        table.Cell().Background(rowBg).Padding(3).AlignRight().Text($"B/.{emp.NetoPago:N2}").FontSize(8);

                        // Sub-tabla con desglose de períodos
                        if (emp.Periodos.Count > 0)
                        {
                            table.Cell().ColumnSpan(8).PaddingLeft(20).PaddingBottom(4).Table(inner =>
                            {
                                inner.ColumnsDefinition(ic =>
                                {
                                    ic.RelativeColumn(2.5f); // N° Planilla
                                    ic.RelativeColumn(1.8f); // Desde
                                    ic.RelativeColumn(1.8f); // Hasta
                                    ic.RelativeColumn(1.5f); // Tipo
                                    ic.RelativeColumn(2f);   // Bruto
                                });

                                inner.Header(ih =>
                                {
                                    var hbg = Colors.LightBlue.Lighten3;
                                    ih.Cell().Background(hbg).Padding(2).Text("N° Planilla").Bold().FontSize(7);
                                    ih.Cell().Background(hbg).Padding(2).AlignCenter().Text("Desde").Bold().FontSize(7);
                                    ih.Cell().Background(hbg).Padding(2).AlignCenter().Text("Hasta").Bold().FontSize(7);
                                    ih.Cell().Background(hbg).Padding(2).AlignCenter().Text("Tipo").Bold().FontSize(7);
                                    ih.Cell().Background(hbg).Padding(2).AlignRight().Text("Bruto").Bold().FontSize(7);
                                });

                                foreach (var p in emp.Periodos)
                                {
                                    inner.Cell().Padding(2).Text(p.NumeroPlanilla).FontSize(7);
                                    inner.Cell().Padding(2).AlignCenter().Text(p.PeriodoDesde.ToString("dd/MM/yyyy")).FontSize(7);
                                    inner.Cell().Padding(2).AlignCenter().Text(p.PeriodoHasta.ToString("dd/MM/yyyy")).FontSize(7);
                                    inner.Cell().Padding(2).AlignCenter().Text(p.TipoPeriodo).FontSize(7);
                                    inner.Cell().Padding(2).AlignRight().Text($"B/.{p.SalarioBruto:N2}").FontSize(7);
                                }
                            });
                        }
                    }

                    // Fila totales
                    var totBg = Colors.Yellow.Lighten3;
                    table.Cell().Background(totBg).Padding(3).Text($"Total: {reporte.Totales.TotalEmpleados} emp.").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).Text("TOTALES").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalDevengado:N2}").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalDecimo:N2}").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalCss:N2}").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalSe:N2}").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalIsr:N2}").Bold().FontSize(8);
                    table.Cell().Background(totBg).Padding(3).AlignRight().Text($"B/.{reporte.Totales.TotalNeto:N2}").Bold().FontSize(8);
                });

                BuildProfessionalFooter(page, reporte.NombreEmpresa);
            });
        });

        return document.GeneratePdf();
    }
}
