import { localDate } from './dates';

type LocaleWithWeekInfo = Intl.Locale & { getWeekInfo?: () => { firstDay: number } };

const daysInWeek = 7;
const weeksShown = 6;

function parse(isoDate: string): Date {
  const [year, month, day] = isoDate.split('-').map(Number);
  return new Date(year, month - 1, day);
}

export function addDays(isoDate: string, days: number): string {
  const date = parse(isoDate);
  date.setDate(date.getDate() + days);
  return localDate(date);
}

export function addMonths(isoDate: string, months: number): string {
  const date = parse(isoDate);
  const lastDay = new Date(date.getFullYear(), date.getMonth() + months + 1, 0).getDate();
  return localDate(new Date(date.getFullYear(), date.getMonth() + months, Math.min(date.getDate(), lastDay)));
}

export function firstWeekday(chosen: number | null, locale?: string): number {
  const { firstDay } = (new Intl.Locale(locale ?? navigator.language) as LocaleWithWeekInfo).getWeekInfo?.() ?? { firstDay: 1 };
  return chosen ?? firstDay % daysInWeek;
}

export function startOfWeek(isoDate: string, weekStart: number): string {
  return addDays(isoDate, -((parse(isoDate).getDay() - weekStart + daysInWeek) % daysInWeek));
}

export function monthWeeks(isoDate: string, weekStart: number): string[][] {
  const first = startOfWeek(`${isoDate.slice(0, 7)}-01`, weekStart);
  return Array.from({ length: weeksShown }, (_, week) =>
    Array.from({ length: daysInWeek }, (_, day) => addDays(first, week * daysInWeek + day)),
  );
}

export function describeDay(isoDate: string, locale: string | undefined, options: Intl.DateTimeFormatOptions): string {
  return new Intl.DateTimeFormat(locale, options).format(parse(isoDate));
}
