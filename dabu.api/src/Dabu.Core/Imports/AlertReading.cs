using Dabu.Core.Imports.Formats;

namespace Dabu.Core.Imports;

public sealed record AlertReading(
    FormatSpec Spec,
    AlertMail Mail,
    string AccountHint,
    DateOnly BookedOn,
    decimal Amount,
    string? Payee,
    string? Reference);
