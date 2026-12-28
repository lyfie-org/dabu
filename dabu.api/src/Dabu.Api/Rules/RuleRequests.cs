using System.ComponentModel.DataAnnotations;
using Dabu.Core.Rules;

namespace Dabu.Api.Rules;

public sealed record RuleRequest([Required, StringLength(80, MinimumLength = 1)] string Name, RuleStage Stage, [Required] RuleConditions When, [Required] RuleActions Then);

public sealed record RuleOrderRequest(RuleStage Stage, [Required] IReadOnlyList<Guid> Order);
