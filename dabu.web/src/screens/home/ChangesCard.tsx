import type { AmountChange, Changes } from '../../api';
import { useAppData } from '../../AppData';
import { describeDay } from '../../calendar';
import { categoryName } from '../../categoryTree';
import { Title } from '../../components/Title';
import { fromMinor, formatWhole, toMinor } from '../../money';

const shortDay = { day: 'numeric', month: 'short' } as const;

export function ChangesCard({ changes }: { changes: Changes }) {
  const { categories, exponentOf, locale } = useAppData();
  const { moneyIn, moneyOut, beforeFrom, beforeTo } = changes;

  function difference({ before, now }: AmountChange): string {
    const exponent = exponentOf(now.currency);
    const change = toMinor(now.amount, exponent) - toMinor(before.amount, exponent);
    if (change === 0n) {
      return 'Same as last month';
    }
    const size = formatWhole(fromMinor(change < 0n ? -change : change, exponent), now.currency, locale);
    return `${size} ${change > 0n ? 'more' : 'less'} than last month`;
  }

  return (
    <section className="card" aria-labelledby="changes-heading">
      <Title
        id="changes-heading"
        help={`Compared with ${describeDay(beforeFrom, locale, shortDay)} to ${describeDay(beforeTo, locale, shortDay)}, the same stretch of last month.`}
      >
        This month so far
      </Title>
      <dl className="worth-split">
        {[
          { label: 'Money in', change: moneyIn },
          { label: 'Money out', change: moneyOut },
        ].map(({ label, change }) => (
          <div key={label}>
            <dt>{label}</dt>
            <dd className="amount">{formatWhole(change.now.amount, change.now.currency, locale)}</dd>
            <dd className="change-note">{difference(change)}</dd>
          </div>
        ))}
      </dl>
      {changes.categories.length > 0 && (
        <ul className="rows">
          {changes.categories.map(({ categoryId, spent }) => (
            <li key={categoryId} className="row">
              <span className="row-text">
                {categoryName(categories, categoryId)}
                <small>{difference(spent)}</small>
              </span>
              <span className="amount">{formatWhole(spent.now.amount, spent.now.currency, locale)}</span>
            </li>
          ))}
        </ul>
      )}
      {changes.missingRates.length > 0 && <p className="faint">{changes.missingRates.join(' and ')} not counted: no exchange rate yet.</p>}
    </section>
  );
}
