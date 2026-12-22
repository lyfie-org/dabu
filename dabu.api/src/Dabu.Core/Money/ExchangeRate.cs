namespace Dabu.Core.Money;

public sealed record ExchangeRate(string Base, string Quote, DateOnly On, decimal Rate, RateSource Source);
