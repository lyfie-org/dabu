using System.Text.Json.Serialization;

namespace Dabu.Core.Imports;

[JsonConverter(typeof(JsonStringEnumConverter<DateOrder>))]
public enum DateOrder
{
    DayMonthYear,
    MonthDayYear,
    YearMonthDay,
}
