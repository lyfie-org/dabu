using System.ComponentModel.DataAnnotations;
using Dabu.Core.Imports;

namespace Dabu.Api.Imports;

public sealed record ImportRequest(
    Guid Id,
    Guid AccountId,
    [Required, RegularExpression("^[0-9a-f]{64}$", ErrorMessage = "Use the file's sha256 from the upload.")] string Sha256,
    [StringLength(64)] string? FormatId,
    ColumnMapping? Mapping,
    Guid? ProfileId,
    [StringLength(200)] string? Password);

public sealed record ProfileRequest([Required, StringLength(64, MinimumLength = 1)] string Name, [Required] ColumnMapping Mapping);

public sealed record AcceptRequest(
    Guid EntryId,
    [StringLength(200)] string? Payee,
    [StringLength(1000)] string? Memo,
    IReadOnlyList<string>? Tags,
    Guid? CategoryId,
    IReadOnlyList<SplitRequest>? Split);

public sealed record SplitRequest(Guid? CategoryId, [Required, StringLength(32)] string Amount);

public sealed record TransferRequest(
    Guid EntryId,
    Guid? OtherRowId,
    Guid? AccountId,
    [StringLength(200)] string? Payee,
    [StringLength(1000)] string? Memo);

public sealed record LinkRequest(Guid EntryId);
