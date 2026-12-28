using System.Text.Json.Serialization;

namespace Dabu.Core.Recurring;

[JsonConverter(typeof(JsonStringEnumConverter<Cadence>))]
public enum Cadence
{
    Weekly,
    Monthly,
    Quarterly,
    Yearly,
}
