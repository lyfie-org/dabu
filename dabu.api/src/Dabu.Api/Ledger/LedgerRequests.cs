using System.ComponentModel.DataAnnotations;

namespace Dabu.Api.Ledger;

public sealed record NewAccountRequest(
    Guid Id,
    [Required, StringLength(64, MinimumLength = 1)] string Name,
    [Required, RegularExpression("^(bank|card|cash|loan|asset|investment)$", ErrorMessage = "Use bank, card, cash, loan, asset or investment.")] string Kind,
    [Required, RegularExpression("^[A-Z]{3}$", ErrorMessage = "Use a three-letter currency code such as INR.")] string Currency,
    [StringLength(32)] string? OpeningBalance,
    DateOnly? OpeningOn);

public sealed record AccountChangeRequest([Required, StringLength(64, MinimumLength = 1)] string Name, bool Closed);

public sealed record ShareRequest(Guid UserId);

public sealed record NewCategoryRequest(Guid Id, Guid? ParentId, [Required, StringLength(64, MinimumLength = 1)] string Name);

public sealed record CategoryChangeRequest([Required, StringLength(64, MinimumLength = 1)] string Name, Guid? ParentId);

public sealed record EntryRequest(
    Guid Id,
    DateOnly BookedOn,
    [StringLength(200)] string? Payee,
    [StringLength(1000)] string? Memo,
    [Required] IReadOnlyList<LineRequest> Lines,
    IReadOnlyList<string>? Tags);

public sealed record LineRequest(
    Guid? AccountId,
    Guid? CategoryId,
    [Required, StringLength(32)] string Amount,
    [RegularExpression("^[A-Z]{3}$")] string? Currency);
