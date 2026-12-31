export function toMinor(amount: string, exponent: number): bigint {
  const negative = amount.startsWith('-');
  const [whole, fraction = ''] = amount.replace(/^[-+]/, '').split('.');
  const digits = BigInt(whole + fraction.padEnd(exponent, '0'));
  return negative ? -digits : digits;
}

export function fromMinor(minor: bigint, exponent: number): string {
  const negative = minor < 0n;
  const digits = (negative ? -minor : minor).toString().padStart(exponent + 1, '0');
  const text = exponent === 0 ? digits : `${digits.slice(0, -exponent)}.${digits.slice(-exponent)}`;
  return negative ? `-${text}` : text;
}

function separators(locale: string | undefined) {
  const parts = new Intl.NumberFormat(locale).formatToParts(12345.6);
  return {
    group: parts.find((part) => part.type === 'group')?.value ?? ',',
    decimal: parts.find((part) => part.type === 'decimal')?.value ?? '.',
  };
}

export function parseTypedAmount(text: string, exponent: number, locale?: string): string | null {
  const { group, decimal } = separators(locale);
  const cleaned = text
    .trim()
    .replace(/[\s\u00a0\u202f]/g, '')
    .split(group)
    .join('')
    .replace(decimal, '.');
  const match = /^\d+(?:\.(\d+))?$/.exec(cleaned);
  if (!match || (match[1]?.length ?? 0) > exponent) {
    return null;
  }
  return fromMinor(toMinor(cleaned, exponent), exponent);
}

export function formatAmount(amount: string, currency: string, locale?: string, signDisplay: 'auto' | 'exceptZero' = 'auto') {
  return new Intl.NumberFormat(locale, { style: 'currency', currency, currencyDisplay: 'narrowSymbol', signDisplay }).format(
    amount as Intl.StringNumericLiteral,
  );
}

export function formatRate(rate: string, locale?: string) {
  return new Intl.NumberFormat(locale, { maximumSignificantDigits: 6 }).format(rate as Intl.StringNumericLiteral);
}

export function formatWhole(amount: string, currency: string, locale?: string, notation: 'standard' | 'compact' = 'standard') {
  return new Intl.NumberFormat(locale, {
    style: 'currency',
    currency,
    currencyDisplay: 'narrowSymbol',
    notation,
    maximumFractionDigits: notation === 'compact' ? 1 : 0,
  }).format(amount as Intl.StringNumericLiteral);
}
