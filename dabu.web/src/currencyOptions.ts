import type { Currency } from './api';
import type { Option } from './components/options';

export function currencyOptions(currencies: Currency[]): Option[] {
  return currencies.map(({ code, name }) => ({ value: code, label: code, detail: name }));
}
