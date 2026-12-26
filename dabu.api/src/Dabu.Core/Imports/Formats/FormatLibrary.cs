using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dabu.Core.Imports.Formats;

public sealed class FormatLibrary
{
    private const string ResourcePrefix = "Dabu.Formats.";
    private const int HeaderSearchRows = 30;
    private const int PdfHeaderSearchLines = 200;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter<FormatKind>(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private static ReadOnlySpan<byte> OldExcelSignature => [0xD0, 0xCF, 0x11, 0xE0];

    private readonly List<FormatSpec> formats;

    public FormatLibrary(IEnumerable<FormatSpec> formats)
    {
        this.formats = formats.OrderBy(format => format.Id, StringComparer.Ordinal).ToList();
        foreach (var format in this.formats)
        {
            if (format.Problems().FirstOrDefault() is { } problem)
            {
                throw new InvalidDataException($"Format {format.Id}: {problem}.");
            }
        }

        if (this.formats.GroupBy(format => format.Id).FirstOrDefault(group => group.Count() > 1) is { } repeated)
        {
            throw new InvalidDataException($"Format {repeated.Key} is defined more than once.");
        }

        if (this.formats.Where(format => format.File is not (FormatKind.Table or FormatKind.Pdf)).GroupBy(format => format.File).FirstOrDefault(group => group.Count() > 1) is { } kind)
        {
            throw new InvalidDataException($"Only one format can read {kind.Key} files.");
        }
    }

    public static FormatLibrary Shipped { get; } = new(LoadEmbedded());

    public IReadOnlyList<FormatSpec> Formats => formats;

    public FormatSpec? Find(string id) => formats.FirstOrDefault(format => format.Id == id);

    public static FormatSpec Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<FormatSpec>(json, Json) ?? throw new InvalidDataException("The format file is empty.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The format file does not follow schema {FormatSpec.CurrentSchema}: {exception.Message}", exception);
        }
    }

    public StatementFile Read(ReadOnlySpan<byte> content, string? password = null)
    {
        if (content.StartsWith("PK\u0003\u0004"u8))
        {
            return Recognise(FileFormat.Xlsx, XlsxReader.Read(content.ToArray()));
        }

        if (content.StartsWith(OldExcelSignature))
        {
            throw new UnreadableStatementException("This is an old Excel file (.xls). Open it in a spreadsheet and save it as .xlsx or CSV.");
        }

        if (content.StartsWith("%PDF"u8))
        {
            return ReadPdf(PdfText.Lines(content.ToArray(), password));
        }

        var text = StatementText.Decode(content);
        if (OfxReader.Recognises(text))
        {
            return OfxReader.Read(text, Standard(FormatKind.Ofx));
        }

        if (QifReader.Recognises(text))
        {
            return QifReader.Read(text, Standard(FormatKind.Qif));
        }

        if (CamtReader.Recognises(text))
        {
            return CamtReader.Read(text, Standard(FormatKind.Camt053));
        }

        if (Mt940Reader.Recognises(text))
        {
            return Mt940Reader.Read(text, Standard(FormatKind.Mt940));
        }

        return Recognise(FileFormat.Csv, CsvReader.Read(text));
    }

    private StatementTable Recognise(FileFormat format, IReadOnlyList<string[]> rows)
    {
        foreach (var spec in formats.Where(spec => spec.File == FormatKind.Table))
        {
            for (var index = 0; index < Math.Min(rows.Count, HeaderSearchRows); index++)
            {
                if (spec.Table!.FirstColumnOfHeader(rows[index]) is { } firstColumn)
                {
                    return new StatementTable(format, rows, spec, index, firstColumn);
                }
            }
        }

        return new StatementTable(format, rows);
    }

    private StatementTable ReadPdf(IReadOnlyList<PdfLine> lines)
    {
        var texts = lines.Select(line => line.CellTexts()).ToList();
        foreach (var spec in formats.Where(spec => spec.File == FormatKind.Pdf))
        {
            for (var index = 0; index < Math.Min(texts.Count, PdfHeaderSearchLines); index++)
            {
                if (spec.Table!.FirstColumnOfHeader(texts[index]) is not null)
                {
                    return new StatementTable(FileFormat.Pdf, PdfTable.Rows(lines, index), spec, index);
                }
            }
        }

        var guessedHeader = MappingGuess.HeaderIndex(texts);
        return new StatementTable(FileFormat.Pdf, PdfTable.Rows(lines, guessedHeader));
    }

    private FormatSpec Standard(FormatKind kind) =>
        formats.FirstOrDefault(format => format.File == kind)
            ?? throw new UnreadableStatementException($"This server has no format for {kind.ToString().ToUpperInvariant()} files.");

    private static IEnumerable<FormatSpec> LoadEmbedded()
    {
        var assembly = typeof(FormatLibrary).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            yield return Parse(reader.ReadToEnd());
        }
    }
}
