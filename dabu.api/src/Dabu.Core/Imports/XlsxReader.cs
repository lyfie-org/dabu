using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Dabu.Core.Imports;

public static partial class XlsxReader
{
    private const long MaxPartBytes = 200L * 1024 * 1024;
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelationshipNamespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly HashSet<int> BuiltInDateFormats = [14, 15, 16, 17, 18, 19, 20, 21, 22, 45, 46, 47];

    public static IReadOnlyList<string[]> Read(byte[] content)
    {
        try
        {
            using var archive = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read);
            var sharedStrings = ReadSharedStrings(archive);
            var dateStyles = ReadDateStyles(archive);
            var sheet = archive.GetEntry(FirstSheetPath(archive))
                ?? throw new UnreadableStatementException("The Excel file has no worksheet.");
            return ReadSheet(sheet, sharedStrings, dateStyles);
        }
        catch (InvalidDataException)
        {
            throw new UnreadableStatementException("The Excel file is damaged or is not an .xlsx file.");
        }
        catch (XmlException)
        {
            throw new UnreadableStatementException("The Excel file is damaged or is not an .xlsx file.");
        }
    }

    private static string FirstSheetPath(ZipArchive archive)
    {
        using var workbook = OpenXml(archive, "xl/workbook.xml");
        if (workbook is null)
        {
            throw new UnreadableStatementException("This zip file is not an Excel workbook.");
        }

        string? relationshipId = null;
        while (workbook.Read())
        {
            if (workbook.NodeType == XmlNodeType.Element && workbook.LocalName == "sheet")
            {
                relationshipId = workbook.GetAttribute("id", RelationshipNamespace);
                break;
            }
        }

        using var relationships = OpenXml(archive, "xl/_rels/workbook.xml.rels");
        while (relationshipId is not null && relationships is not null && relationships.Read())
        {
            if (relationships.NodeType == XmlNodeType.Element
                && relationships.LocalName == "Relationship"
                && relationships.GetAttribute("Id") == relationshipId
                && relationships.GetAttribute("Target") is { } target)
            {
                return target.StartsWith('/') ? target[1..] : $"xl/{target}";
            }
        }

        return "xl/worksheets/sheet1.xml";
    }

    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        using var reader = OpenXml(archive, "xl/sharedStrings.xml");
        return reader is null ? [] : Elements(reader, "si").Select(TextOf).ToList();
    }

    private static HashSet<int> ReadDateStyles(ZipArchive archive)
    {
        var dateStyles = new HashSet<int>();
        using var reader = OpenXml(archive, "xl/styles.xml");
        if (reader is null)
        {
            return dateStyles;
        }

        var customDateFormats = new HashSet<int>();
        var styleIndex = 0;
        var inCellFormats = false;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "cellXfs")
            {
                inCellFormats = false;
            }

            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            if (reader.LocalName == "numFmt" && IsDateFormat(reader.GetAttribute("formatCode")))
            {
                customDateFormats.Add(int.Parse(reader.GetAttribute("numFmtId") ?? "0", CultureInfo.InvariantCulture));
            }
            else if (reader.LocalName == "cellXfs")
            {
                inCellFormats = !reader.IsEmptyElement;
            }
            else if (inCellFormats && reader.LocalName == "xf")
            {
                var formatId = int.Parse(reader.GetAttribute("numFmtId") ?? "0", CultureInfo.InvariantCulture);
                if (BuiltInDateFormats.Contains(formatId) || customDateFormats.Contains(formatId))
                {
                    dateStyles.Add(styleIndex);
                }

                styleIndex++;
            }
        }

        return dateStyles;
    }

    private static bool IsDateFormat(string? formatCode) =>
        formatCode is not null && DateTokens().IsMatch(QuotedOrBracketed().Replace(formatCode, ""));

    private static List<string[]> ReadSheet(ZipArchiveEntry sheet, List<string> sharedStrings, HashSet<int> dateStyles)
    {
        var rows = new List<string[]>();
        using var reader = OpenXml(sheet);
        foreach (var row in Elements(reader, "row"))
        {
            var rowNumber = (int?)row.Attribute("r") ?? rows.Count + 1;
            if (rowNumber > StatementTable.MaxRows)
            {
                throw new UnreadableStatementException($"The file has more than {StatementTable.MaxRows:N0} rows. Split it into smaller files.");
            }

            while (rows.Count < rowNumber - 1)
            {
                rows.Add([]);
            }

            rows.Add(ReadRow(row, sharedStrings, dateStyles));
        }

        return rows;
    }

    private static string[] ReadRow(XElement row, List<string> sharedStrings, HashSet<int> dateStyles)
    {
        var cells = new List<string>();
        foreach (var cell in row.Elements(Main + "c"))
        {
            var column = (string?)cell.Attribute("r") is { } reference ? ColumnIndex(reference) : cells.Count;
            if (column >= StatementTable.MaxColumns)
            {
                throw new UnreadableStatementException($"A row has more than {StatementTable.MaxColumns} columns.");
            }

            var type = (string?)cell.Attribute("t");
            var value = type == "inlineStr"
                ? cell.Element(Main + "is") is { } inline ? TextOf(inline) : ""
                : (string?)cell.Element(Main + "v") ?? "";
            while (cells.Count < column)
            {
                cells.Add("");
            }

            cells.Add(Present(value, type, dateStyles.Contains((int?)cell.Attribute("s") ?? 0), sharedStrings));
        }

        return [.. cells];
    }

    private static string Present(string value, string? type, bool dateStyle, List<string> sharedStrings)
    {
        switch (type)
        {
            case "s":
                var index = int.Parse(value, CultureInfo.InvariantCulture);
                return index < sharedStrings.Count ? sharedStrings[index] : "";
            case "str" or "inlineStr" or "e":
                return value;
            case "b":
                return value == "1" ? "TRUE" : "FALSE";
        }

        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            return value;
        }

        if (dateStyle && number is >= 1 and < 2958466)
        {
            return DateOnly.FromDateTime(DateTime.FromOADate(number)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        return ((decimal)number).ToString(CultureInfo.InvariantCulture);
    }

    private static string TextOf(XElement element) =>
        string.Concat(element.Descendants(Main + "t").Where(text => text.Parent?.Name.LocalName != "rPh").Select(text => text.Value));

    private static IEnumerable<XElement> Elements(XmlReader reader, string localName)
    {
        reader.MoveToContent();
        while (!reader.EOF)
        {
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == localName)
            {
                yield return (XElement)XNode.ReadFrom(reader);
            }
            else
            {
                reader.Read();
            }
        }
    }

    private static int ColumnIndex(string reference)
    {
        var index = 0;
        foreach (var character in reference.TakeWhile(char.IsAsciiLetter))
        {
            index = index * 26 + char.ToUpperInvariant(character) - 'A' + 1;
        }

        return index - 1;
    }

    private static XmlReader? OpenXml(ZipArchive archive, string path) =>
        archive.GetEntry(path) is { } entry ? OpenXml(entry) : null;

    private static XmlReader OpenXml(ZipArchiveEntry entry)
    {
        if (entry.Length > MaxPartBytes)
        {
            throw new UnreadableStatementException("The Excel file is too large to read.");
        }

        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        return XmlReader.Create(new LimitedStream(entry.Open(), MaxPartBytes), settings);
    }

    [GeneratedRegex("[dmy]", RegexOptions.IgnoreCase)]
    private static partial Regex DateTokens();

    [GeneratedRegex("\"[^\"]*\"|\\[[^\\]]*\\]")]
    private static partial Regex QuotedOrBracketed();
}
