using System.Text.Json.Serialization;

namespace Dabu.Core.Recurring;

[JsonConverter(typeof(JsonStringEnumConverter<BillStatus>))]
public enum BillStatus
{
    Paid,
    Due,
    Missed,
    Upcoming,
}
