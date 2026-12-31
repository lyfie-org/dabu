import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { api, type ExpectedPayment, type Forecast } from '../../api';
import { useAppData } from '../../AppData';
import { describeDay } from '../../calendar';
import { Disclosure } from '../../components/Disclosure';
import { ErrorText } from '../../components/ErrorText';
import { Segmented } from '../../components/Segmented';
import { formatDate } from '../../dates';
import { failureText } from '../../failure';
import { formatAmount, formatWhole } from '../../money';
import { ForecastChart } from './ForecastChart';

const daysInWeek = 7;

export function ForecastScreen() {
  const { accounts, settings, locale } = useAppData();
  const [days, setDays] = useState<'30' | '60' | '90'>('30');
  const [forecast, setForecast] = useState<Forecast>();
  const [error, setError] = useState<string>();
  const hasOpenAccounts = accounts.some((account) => !account.closed);

  useEffect(() => {
    let current = true;
    api
      .forecast(Number(days))
      .then((loaded) => {
        if (current) {
          setForecast(loaded);
          setError(undefined);
        }
      })
      .catch((failure: unknown) => current && setError(failureText(failure)));
    return () => {
      current = false;
    };
  }, [days]);

  if (!hasOpenAccounts) {
    return (
      <>
        <h1>Forecast</h1>
        <p className="empty">
          <Link to="/accounts">Add an account</Link> to see where your money is heading.
        </p>
      </>
    );
  }

  const end = forecast?.points.at(-1);
  const rough = (amount: string, currency: string) => formatWhole(amount, currency, locale);
  const date = (isoDate: string) => formatDate(isoDate, settings.dateFormat, locale);
  const accountName = (id: string) => accounts.find((account) => account.id === id)?.name ?? '';

  return (
    <>
      <div className="page-head">
        <h1>Forecast</h1>
        <Segmented
          label="Days ahead"
          value={days}
          options={[
            { value: '30', label: '30 days' },
            { value: '60', label: '60' },
            { value: '90', label: '90' },
          ]}
          onChange={setDays}
        />
      </div>
      <ErrorText>{error}</ErrorText>

      {forecast && end && (
        <>
          <section className="card card-hero" aria-label="Expected balance">
            <p className="hero-label">By {describeDay(end.on, locale, { day: 'numeric', month: 'long' })}, about</p>
            <p className="hero-figure">{rough(end.expected.amount, end.expected.currency)}</p>
            {end.low.amount !== end.high.amount && (
              <p className="faint">
                Likely between {rough(end.low.amount, end.low.currency)} and {rough(end.high.amount, end.high.currency)}
              </p>
            )}
            <ForecastChart points={forecast.points} />
            <Disclosure summary="Week by week">
              <table className="ledger-table">
                <thead>
                  <tr>
                    <th>Date</th>
                    <th className="numeric">Low</th>
                    <th className="numeric">Expected</th>
                    <th className="numeric">High</th>
                  </tr>
                </thead>
                <tbody>
                  {forecast.points
                    .filter((_, index) => index % daysInWeek === 0)
                    .map((point) => (
                      <tr key={point.on}>
                        <td>{date(point.on)}</td>
                        {[point.low, point.expected, point.high].map((balance, column) => (
                          <td key={column} className="amount">
                            {rough(balance.amount, balance.currency)}
                          </td>
                        ))}
                      </tr>
                    ))}
                </tbody>
              </table>
            </Disclosure>
          </section>

          <section className="section" aria-labelledby="coming-heading">
            <h2 id="coming-heading" className="section-title">
              Coming up
            </h2>
            {forecast.payments.length === 0 ? (
              <p className="empty">
                Nothing due. <Link to="/bills">Track your bills and salary</Link> to see them here.
              </p>
            ) : (
              <ul className="rows group">
                {forecast.payments.map((payment) => (
                  <li key={`${payment.itemId}-${payment.dueOn}`} className="row">
                    <span className="row-text">
                      {payment.name}
                      <small>
                        {date(payment.dueOn)} · {accountName(payment.accountId)}
                      </small>
                    </span>
                    <span className="row-value">
                      <span className="amount">{formatAmount(payment.amount.amount, payment.amount.currency, locale)}</span>
                      {payment.low.amount !== payment.high.amount && <small>{paymentRange(payment, rough)}</small>}
                    </span>
                  </li>
                ))}
              </ul>
            )}
          </section>

          <Assumptions forecast={forecast} rough={rough} />
        </>
      )}
    </>
  );
}

function paymentRange({ low, high }: ExpectedPayment, rough: (amount: string, currency: string) => string): string {
  const ends = [low, high].map(({ amount, currency }) => rough(amount.replace('-', ''), currency));
  return (low.amount.startsWith('-') ? ends.reverse() : ends).join(' to ');
}

function Assumptions({ forecast, rough }: { forecast: Forecast; rough: (amount: string, currency: string) => string }) {
  const { start, everyday, payments, ownTransfers, missingRates } = forecast;
  const countsIncome = payments.some((payment) => !payment.amount.amount.startsWith('-'));

  return (
    <section className="section" aria-labelledby="assumptions-heading">
      <h2 id="assumptions-heading" className="section-title">
        What this assumes
      </h2>
      <ul className="card assumptions">
        <li>You start with {rough(start.amount, start.currency)} across bank, cash and card accounts.</li>
        <li>
          {everyday
            ? everydayText(
                rough(everyday.low.amount, everyday.low.currency),
                rough(everyday.high.amount, everyday.high.currency),
                everyday.months,
              )
            : 'Everyday spending isn’t counted yet. Dabu needs a month of history first.'}
        </li>
        <li>
          {countsIncome ? (
            'Only income you track in Bills is counted.'
          ) : (
            <>
              No income is counted. <Link to="/bills">Add your salary</Link> to include it.
            </>
          )}
        </li>
        {ownTransfers.length > 0 && <li>{ownTransfers.join(', ')} left out: money moving between your own accounts.</li>}
        {missingRates.length > 0 && (
          <li>
            Your {missingRates.join(' and ')} money isn&rsquo;t counted. <Link to="/rates">Add an exchange rate</Link>
          </li>
        )}
      </ul>
    </section>
  );
}

function everydayText(low: string, high: string, months: number): string {
  const history = months === 1 ? 'the last 30 days' : `the last ${months * 30} days`;
  const range = low === high ? low : `${low} to ${high}`;
  return `Everyday spending stays at ${range} a month, as in ${history}.`;
}
