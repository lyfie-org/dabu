using Dabu.Core.Money;

namespace Dabu.Core.Ledger;

public sealed record Holding(
    Guid Id,
    Guid AccountId,
    string Name,
    long QuantityScaled,
    long PriceScaled,
    DateOnly PricedOn,
    DateTimeOffset UpdatedAt)
{
    public long ValueIn(Currency currency)
    {
        var quantity = FixedPoint.ToDecimal(QuantityScaled, FixedPoint.QuantityScale);
        var price = FixedPoint.ToDecimal(PriceScaled, FixedPoint.QuantityScale);
        return (long)decimal.Round(quantity * price * FixedPoint.Pow10(currency.Exponent), MidpointRounding.ToEven);
    }
}
