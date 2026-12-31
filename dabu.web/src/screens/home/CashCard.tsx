import { Link } from 'react-router';
import { CaretRight } from '@phosphor-icons/react';
import type { Forecast } from '../../api';
import { useAppData } from '../../AppData';
import { describeDay } from '../../calendar';
import { formatWhole } from '../../money';

const shortDay = { day: 'numeric', month: 'short' } as const;

export function CashCard({ forecast }: { forecast: Forecast }) {
  const { locale } = useAppData();
  const { start, lowest } = forecast;
  const end = forecast.points[forecast.points.length - 1];
  const dips = lowest.on !== end.on && lowest.on !== forecast.points[0].on;

  return (
    <section className="card" aria-labelledby="cash-heading">
      <div className="card-head">
        <h2 id="cash-heading">Cash ahead</h2>
        <Link to="/forecast" className="card-link">
          Forecast
          <CaretRight size={14} aria-hidden="true" />
        </Link>
      </div>
      <dl className="worth-split">
        <div>
          <dt>Today</dt>
          <dd className="amount">{formatWhole(start.amount, start.currency, locale)}</dd>
        </div>
        <div>
          <dt>By {describeDay(end.on, locale, shortDay)}, about</dt>
          <dd className="amount">{formatWhole(end.expected.amount, end.expected.currency, locale)}</dd>
        </div>
      </dl>
      {dips && (
        <p className="faint">
          Lowest around {describeDay(lowest.on, locale, shortDay)}, at about{' '}
          {formatWhole(lowest.expected.amount, lowest.expected.currency, locale)}
        </p>
      )}
    </section>
  );
}
