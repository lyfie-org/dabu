using System.ComponentModel.DataAnnotations;
using Dabu.Core.Recurring;

namespace Dabu.Api.Recurring;

public sealed record RecurringRequest(
    Guid AccountId,
    [Required, StringLength(120, MinimumLength = 1)] string Name,
    [StringLength(200)] string? PayeeKey,
    Guid? CategoryId,
    [Required, StringLength(32)] string Amount,
    Cadence Cadence,
    DateOnly FirstDue,
    [Range(0, 100)] int? TolerancePercent);

public sealed record DismissRequest(Guid AccountId, [Required, StringLength(200)] string PayeeKey);
