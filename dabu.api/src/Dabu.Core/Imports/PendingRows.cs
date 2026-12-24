namespace Dabu.Core.Imports;

public sealed record PendingRows(IReadOnlyList<ImportRow> Rows, int Waiting);
