import type { Option } from '../../components/SelectField';

const followDefault = '';

export const localeOptions: Option[] = [
  { value: followDefault, label: 'Same as this browser' },
  { value: 'en-IN', label: 'English (India)' },
  { value: 'hi-IN', label: 'Hindi (India)' },
  { value: 'en-US', label: 'English (United States)' },
  { value: 'en-GB', label: 'English (United Kingdom)' },
  { value: 'en-AE', label: 'English (United Arab Emirates)' },
  { value: 'en-SG', label: 'English (Singapore)' },
  { value: 'en-AU', label: 'English (Australia)' },
  { value: 'en-CA', label: 'English (Canada)' },
  { value: 'de-DE', label: 'German (Germany)' },
  { value: 'fr-FR', label: 'French (France)' },
  { value: 'es-ES', label: 'Spanish (Spain)' },
  { value: 'ja-JP', label: 'Japanese (Japan)' },
];

export const currencyOptions: Option[] = [
  { value: followDefault, label: 'Not chosen yet' },
  ...['INR', 'USD', 'EUR', 'GBP', 'AED', 'SGD', 'AUD', 'CAD', 'CHF', 'JPY'].map((code) => ({ value: code, label: code })),
];

export const dateFormatOptions: Option[] = [
  { value: followDefault, label: 'Same as the language' },
  { value: 'iso', label: '2026-12-31' },
  { value: 'dmy', label: '31/12/2026' },
  { value: 'mdy', label: '12/31/2026' },
];

export const weekStartOptions: Option[] = [
  { value: followDefault, label: 'Same as the language' },
  { value: '1', label: 'Monday' },
  { value: '0', label: 'Sunday' },
  { value: '6', label: 'Saturday' },
];

export const monthOptions: Option[] = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
].map((month, index) => ({ value: String(index + 1), label: month }));

export const monthDayOptions: Option[] = Array.from({ length: 28 }, (_, index) => ({
  value: String(index + 1),
  label: String(index + 1),
}));
