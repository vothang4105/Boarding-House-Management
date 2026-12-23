using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace MBHMS.Infrastructure.Services;

/// <summary>
/// Bộ tạo tệp Excel chuẩn ECMA-376 OpenXML (.xlsx) thuần .NET 10 không cần phụ thuộc bên thứ ba (FR-43).
/// </summary>
public static class SimpleXlsxWorkbookBuilder
{
    public enum CellKind
    {
        Text = 0,
        CurrencyVnd = 2,
        Percent = 3,
        Integer = 4,
        TotalText = 5,
        TotalCurrencyVnd = 6,
        TotalInteger = 7
    }

    public sealed record XlsxCell(object? Value, CellKind Kind = CellKind.Text);

    private static readonly XNamespace MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PkgRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace ContentTypesNs = "http://schemas.openxmlformats.org/package/2006/content-types";

    public static byte[] BuildSingleSheetWorkbook(
        string sheetName,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<XlsxCell>> rows)
    {
        var safeSheetName = SanitizeSheetName(sheetName);
        var columnWidths = ComputeColumnWidths(headers, rows);

        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteXmlEntry(archive, "[Content_Types].xml", BuildContentTypes());
            WriteXmlEntry(archive, "_rels/.rels", BuildRootRels());
            WriteXmlEntry(archive, "xl/workbook.xml", BuildWorkbook(safeSheetName));
            WriteXmlEntry(archive, "xl/_rels/workbook.xml.rels", BuildWorkbookRels());
            WriteXmlEntry(archive, "xl/styles.xml", BuildStyles());
            WriteXmlEntry(archive, "xl/worksheets/sheet1.xml", BuildWorksheet(headers, rows, columnWidths));
        }

        return memoryStream.ToArray();
    }

    private static XDocument BuildContentTypes()
    {
        return new XDocument(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(ContentTypesNs + "Types",
                new XElement(ContentTypesNs + "Default",
                    new XAttribute("Extension", "rels"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(ContentTypesNs + "Default",
                    new XAttribute("Extension", "xml"),
                    new XAttribute("ContentType", "application/xml")),
                new XElement(ContentTypesNs + "Override",
                    new XAttribute("PartName", "/xl/workbook.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new XElement(ContentTypesNs + "Override",
                    new XAttribute("PartName", "/xl/worksheets/sheet1.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")),
                new XElement(ContentTypesNs + "Override",
                    new XAttribute("PartName", "/xl/styles.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"))));
    }

    private static XDocument BuildRootRels()
    {
        return new XDocument(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(PkgRelNs + "Relationships",
                new XElement(PkgRelNs + "Relationship",
                    new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                    new XAttribute("Target", "xl/workbook.xml"))));
    }

    private static XDocument BuildWorkbook(string sheetName)
    {
        return new XDocument(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(MainNs + "workbook",
                new XAttribute(XNamespace.Xmlns + "r", RelNs),
                new XElement(MainNs + "sheets",
                    new XElement(MainNs + "sheet",
                        new XAttribute("name", sheetName),
                        new XAttribute("sheetId", "1"),
                        new XAttribute(RelNs + "id", "rId1")))));
    }

    private static XDocument BuildWorkbookRels()
    {
        return new XDocument(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(PkgRelNs + "Relationships",
                new XElement(PkgRelNs + "Relationship",
                    new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                    new XAttribute("Target", "worksheets/sheet1.xml")),
                new XElement(PkgRelNs + "Relationship",
                    new XAttribute("Id", "rId2"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"),
                    new XAttribute("Target", "styles.xml"))));
    }

    private static XDocument BuildStyles()
    {
        return new XDocument(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(MainNs + "styleSheet",
                new XElement(MainNs + "numFmts",
                    new XAttribute("count", "3"),
                    new XElement(MainNs + "numFmt",
                        new XAttribute("numFmtId", "164"),
                        new XAttribute("formatCode", "#,##0\"₫\"")),
                    new XElement(MainNs + "numFmt",
                        new XAttribute("numFmtId", "165"),
                        new XAttribute("formatCode", "0.0\"%\"")),
                    new XElement(MainNs + "numFmt",
                        new XAttribute("numFmtId", "166"),
                        new XAttribute("formatCode", "#,##0"))),
                new XElement(MainNs + "fonts",
                    new XAttribute("count", "3"),
                    // 0: Normal
                    new XElement(MainNs + "font",
                        new XElement(MainNs + "sz", new XAttribute("val", "11")),
                        new XElement(MainNs + "color", new XAttribute("rgb", "FF0D2422")),
                        new XElement(MainNs + "name", new XAttribute("val", "Calibri"))),
                    // 1: Header white bold
                    new XElement(MainNs + "font",
                        new XElement(MainNs + "b"),
                        new XElement(MainNs + "sz", new XAttribute("val", "11")),
                        new XElement(MainNs + "color", new XAttribute("rgb", "FFFFFFFF")),
                        new XElement(MainNs + "name", new XAttribute("val", "Calibri"))),
                    // 2: Total dark bold
                    new XElement(MainNs + "font",
                        new XElement(MainNs + "b"),
                        new XElement(MainNs + "sz", new XAttribute("val", "11")),
                        new XElement(MainNs + "color", new XAttribute("rgb", "FF0F766E")),
                        new XElement(MainNs + "name", new XAttribute("val", "Calibri")))),
                new XElement(MainNs + "fills",
                    new XAttribute("count", "4"),
                    new XElement(MainNs + "fill", new XElement(MainNs + "patternFill", new XAttribute("patternType", "none"))),
                    new XElement(MainNs + "fill", new XElement(MainNs + "patternFill", new XAttribute("patternType", "gray125"))),
                    // 2: Header Trust Teal #0F766E
                    new XElement(MainNs + "fill",
                        new XElement(MainNs + "patternFill",
                            new XAttribute("patternType", "solid"),
                            new XElement(MainNs + "fgColor", new XAttribute("rgb", "FF0F766E")),
                            new XElement(MainNs + "bgColor", new XAttribute("indexed", "64")))),
                    // 3: Total row soft mint #F0FDFA
                    new XElement(MainNs + "fill",
                        new XElement(MainNs + "patternFill",
                            new XAttribute("patternType", "solid"),
                            new XElement(MainNs + "fgColor", new XAttribute("rgb", "FFF0FDFA")),
                            new XElement(MainNs + "bgColor", new XAttribute("indexed", "64"))))),
                new XElement(MainNs + "borders",
                    new XAttribute("count", "2"),
                    new XElement(MainNs + "border",
                        new XElement(MainNs + "left"),
                        new XElement(MainNs + "right"),
                        new XElement(MainNs + "top"),
                        new XElement(MainNs + "bottom"),
                        new XElement(MainNs + "diagonal")),
                    new XElement(MainNs + "border",
                        CreateBorderSide("left"),
                        CreateBorderSide("right"),
                        CreateBorderSide("top"),
                        CreateBorderSide("bottom"),
                        new XElement(MainNs + "diagonal"))),
                new XElement(MainNs + "cellStyleXfs",
                    new XAttribute("count", "1"),
                    new XElement(MainNs + "xf",
                        new XAttribute("numFmtId", "0"),
                        new XAttribute("fontId", "0"),
                        new XAttribute("fillId", "0"),
                        new XAttribute("borderId", "0"))),
                new XElement(MainNs + "cellXfs",
                    new XAttribute("count", "8"),
                    // 0: Normal Text
                    CreateCellXf(numFmtId: 0, fontId: 0, fillId: 0, borderId: 1, horizontal: "left"),
                    // 1: Header
                    CreateCellXf(numFmtId: 0, fontId: 1, fillId: 2, borderId: 1, horizontal: "center"),
                    // 2: Currency VND
                    CreateCellXf(numFmtId: 164, fontId: 0, fillId: 0, borderId: 1, horizontal: "right"),
                    // 3: Percent
                    CreateCellXf(numFmtId: 165, fontId: 0, fillId: 0, borderId: 1, horizontal: "right"),
                    // 4: Integer
                    CreateCellXf(numFmtId: 166, fontId: 0, fillId: 0, borderId: 1, horizontal: "right"),
                    // 5: Total Text
                    CreateCellXf(numFmtId: 0, fontId: 2, fillId: 3, borderId: 1, horizontal: "left"),
                    // 6: Total Currency VND
                    CreateCellXf(numFmtId: 164, fontId: 2, fillId: 3, borderId: 1, horizontal: "right"),
                    // 7: Total Integer
                    CreateCellXf(numFmtId: 166, fontId: 2, fillId: 3, borderId: 1, horizontal: "right"))));
    }

    private static XElement CreateBorderSide(string name)
    {
        return new XElement(MainNs + name,
            new XAttribute("style", "thin"),
            new XElement(MainNs + "color", new XAttribute("rgb", "FFD9E4E2")));
    }

    private static XElement CreateCellXf(int numFmtId, int fontId, int fillId, int borderId, string horizontal)
    {
        return new XElement(MainNs + "xf",
            new XAttribute("numFmtId", numFmtId),
            new XAttribute("fontId", fontId),
            new XAttribute("fillId", fillId),
            new XAttribute("borderId", borderId),
            new XAttribute("xfId", "0"),
            new XAttribute("applyNumberFormat", numFmtId > 0 ? "1" : "0"),
            new XAttribute("applyFont", "1"),
            new XAttribute("applyFill", fillId > 0 ? "1" : "0"),
            new XAttribute("applyBorder", "1"),
            new XAttribute("applyAlignment", "1"),
            new XElement(MainNs + "alignment",
                new XAttribute("horizontal", horizontal),
                new XAttribute("vertical", "center")));
    }

    private static XDocument BuildWorksheet(
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<XlsxCell>> rows,
        IReadOnlyList<double> columnWidths)
    {
        var colsElement = new XElement(MainNs + "cols");
        for (var i = 0; i < columnWidths.Count; i++)
        {
            colsElement.Add(new XElement(MainNs + "col",
                new XAttribute("min", i + 1),
                new XAttribute("max", i + 1),
                new XAttribute("width", columnWidths[i].ToString("0.0", CultureInfo.InvariantCulture)),
                new XAttribute("customWidth", "1")));
        }

        var sheetData = new XElement(MainNs + "sheetData");

        // Row 1: Header
        var headerRow = new XElement(MainNs + "row",
            new XAttribute("r", "1"),
            new XAttribute("ht", "24"),
            new XAttribute("customHeight", "1"));
        for (var c = 0; c < headers.Count; c++)
        {
            headerRow.Add(BuildTextCell(GetCellReference(1, c), headers[c], styleIndex: 1));
        }
        sheetData.Add(headerRow);

        // Data rows
        for (var r = 0; r < rows.Count; r++)
        {
            var rowNumber = r + 2;
            var rowElement = new XElement(MainNs + "row", new XAttribute("r", rowNumber));
            var rowCells = rows[r];
            for (var c = 0; c < rowCells.Count; c++)
            {
                var cell = rowCells[c];
                var cellRef = GetCellReference(rowNumber, c);
                var styleIndex = (int)cell.Kind;

                if (cell.Kind is CellKind.CurrencyVnd or CellKind.Percent or CellKind.Integer or CellKind.TotalCurrencyVnd or CellKind.TotalInteger
                    && TryConvertToDecimal(cell.Value, out var numericValue))
                {
                    rowElement.Add(new XElement(MainNs + "c",
                        new XAttribute("r", cellRef),
                        new XAttribute("s", styleIndex),
                        new XElement(MainNs + "v", numericValue.ToString(CultureInfo.InvariantCulture))));
                }
                else
                {
                    rowElement.Add(BuildTextCell(cellRef, cell.Value?.ToString() ?? string.Empty, styleIndex));
                }
            }
            sheetData.Add(rowElement);
        }

        return new XDocument(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(MainNs + "worksheet",
                colsElement,
                sheetData));
    }

    private static XElement BuildTextCell(string cellRef, string text, int styleIndex)
    {
        return new XElement(MainNs + "c",
            new XAttribute("r", cellRef),
            new XAttribute("t", "inlineStr"),
            new XAttribute("s", styleIndex),
            new XElement(MainNs + "is",
                new XElement(MainNs + "t",
                    new XAttribute(XNamespace.Xml + "space", "preserve"),
                    SanitizeXmlString(text))));
    }

    private static bool TryConvertToDecimal(object? value, out decimal number)
    {
        switch (value)
        {
            case decimal d:
                number = d;
                return true;
            case int i:
                number = i;
                return true;
            case long l:
                number = l;
                return true;
            case double dbl:
                number = (decimal)dbl;
                return true;
            case float f:
                number = (decimal)f;
                return true;
            default:
                number = 0m;
                return false;
        }
    }

    private static IReadOnlyList<double> ComputeColumnWidths(
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<XlsxCell>> rows)
    {
        var widths = new double[headers.Count];
        for (var i = 0; i < headers.Count; i++)
        {
            widths[i] = Math.Max(14, headers[i].Length + 5);
        }

        foreach (var row in rows)
        {
            for (var c = 0; c < Math.Min(row.Count, widths.Length); c++)
            {
                var text = row[c].Value?.ToString() ?? string.Empty;
                var estimated = Math.Min(42, Math.Max(12, text.Length + 4));
                if (estimated > widths[c])
                {
                    widths[c] = estimated;
                }
            }
        }

        return widths;
    }

    private static string GetCellReference(int rowNumber, int colIndexZeroBased)
    {
        var col = colIndexZeroBased + 1;
        var sb = new StringBuilder();
        while (col > 0)
        {
            var rem = (col - 1) % 26;
            sb.Insert(0, (char)('A' + rem));
            col = (col - 1) / 26;
        }
        sb.Append(rowNumber);
        return sb.ToString();
    }

    private static string SanitizeSheetName(string raw)
    {
        var invalidChars = new[] { '\\', '/', '*', '[', ']', ':', '?' };
        var cleaned = new string(raw.Where(ch => !invalidChars.Contains(ch)).ToArray()).Trim();
        if (string.IsNullOrEmpty(cleaned)) cleaned = "BaoCao";
        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }

    private static string SanitizeXmlString(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            if (ch == 0x9 || ch == 0xA || ch == 0xD || ch >= 0x20)
            {
                sb.Append(ch);
            }
        }
        return sb.ToString();
    }

    private static void WriteXmlEntry(ZipArchive archive, string entryPath, XDocument document)
    {
        var entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        document.Save(writer, SaveOptions.DisableFormatting);
    }
}
