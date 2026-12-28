using System.Text.Json.Serialization;

namespace Dabu.Core.Rules;

[JsonConverter(typeof(JsonStringEnumConverter<MoneyDirection>))]
public enum MoneyDirection
{
    Out,
    In,
}
