using System.Text.Json.Serialization;

namespace Dabu.Core.Rules;

[JsonConverter(typeof(JsonStringEnumConverter<RuleStage>))]
public enum RuleStage
{
    Pre,
    Default,
    Post,
}
