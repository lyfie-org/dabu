using System.ComponentModel.DataAnnotations;

namespace Dabu.Api.Budgets;

public sealed record BudgetRequest(Guid CategoryId, [Required, StringLength(32)] string Limit, bool Rollover);
