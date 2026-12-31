const euroRegions = ['AT', 'BE', 'DE', 'ES', 'FI', 'FR', 'GR', 'IE', 'IT', 'NL', 'PT'];

const regionCurrencies: Record<string, string> = {
  IN: 'INR',
  US: 'USD',
  GB: 'GBP',
  AE: 'AED',
  SA: 'SAR',
  QA: 'QAR',
  KW: 'KWD',
  SG: 'SGD',
  AU: 'AUD',
  NZ: 'NZD',
  CA: 'CAD',
  CH: 'CHF',
  JP: 'JPY',
  ...Object.fromEntries(euroRegions.map((region) => [region, 'EUR'])),
};

export function localCurrency(language: string): string {
  return regionCurrencies[new Intl.Locale(language).region ?? ''] ?? 'INR';
}
