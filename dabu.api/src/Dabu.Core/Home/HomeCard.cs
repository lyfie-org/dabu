using System.Text.Json.Serialization;

namespace Dabu.Core.Home;

[JsonConverter(typeof(JsonStringEnumConverter<HomeCard>))]
public enum HomeCard
{
    NetWorth,
    Attention,
    Changes,
    Budgets,
    Bills,
    Accounts,
    Cash,
}
