namespace Dabu.Core.Imports;

public sealed record StatementTable(TableFormat Format, IReadOnlyList<string[]> Rows)
{
    public const int MaxBytes = 20 * 1024 * 1024;
    public const int MaxRows = 50_000;
    public const int MaxColumns = 100;

    private static ReadOnlySpan<byte> OldExcelSignature => [0xD0, 0xCF, 0x11, 0xE0];

    public int ColumnCount => Rows.Count == 0 ? 0 : Rows.Max(row => row.Length);

    public static StatementTable Read(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith("PK\u0003\u0004"u8))
        {
            return new StatementTable(TableFormat.Xlsx, XlsxReader.Read(content.ToArray()));
        }

        if (content.StartsWith(OldExcelSignature))
        {
            throw new UnreadableStatementException("This is an old Excel file (.xls). Open it in a spreadsheet and save it as .xlsx or CSV.");
        }

        if (content.StartsWith("%PDF"u8))
        {
            throw new UnreadableStatementException("Dabu cannot read PDF statements yet. Download the statement from your bank as CSV or Excel instead.");
        }

        return new StatementTable(TableFormat.Csv, CsvReader.Read(content));
    }
}
