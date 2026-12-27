import type { DateFormat } from './api';

export function today(): string {
  return localDate(new Date());
}

export function localDate(moment: Date | string): string {
  const date = typeof moment === 'string' ? new Date(moment) : moment;
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

export function formatDate(isoDate: string, dateFormat: DateFormat | null, locale?: string): string {
  const [year, month, day] = isoDate.split('-');
  switch (dateFormat) {
    case 'iso':
      return isoDate;
    case 'dmy':
      return `${day}/${month}/${year}`;
    case 'mdy':
      return `${month}/${day}/${year}`;
    default:
      return new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' }).format(
        new Date(`${isoDate}T00:00:00Z`),
      );
  }
}
