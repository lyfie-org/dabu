namespace Dabu.Core.Money;

public sealed record Conversion(long MinorUnits, ExchangeRate? RateUsed);
