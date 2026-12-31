import { useState, type KeyboardEvent, type PointerEvent } from 'react';
import type { ForecastPoint } from '../../api';
import { useAppData } from '../../AppData';
import { describeDay } from '../../calendar';
import { formatWhole } from '../../money';
import { chartScale, heightOf } from './chartScale';

const shortDay = { day: 'numeric', month: 'short' } as const;

export function ForecastChart({ points }: { points: ForecastPoint[] }) {
  const { locale } = useAppData();
  const [active, setActive] = useState<number>();
  const scale = chartScale(points);
  const last = points.length - 1;
  const { currency } = points[0].expected;
  const across = (index: number) => (index / last) * 100;
  const corner = (index: number, amount: string) => `${across(index)},${heightOf(Number(amount), scale)}`;
  const highEdge = points.map((point, index) => corner(index, point.high.amount));
  const lowEdge = points.map((point, index) => corner(index, point.low.amount)).reverse();
  const line = points.map((point, index) => corner(index, point.expected.amount));
  const shown = active === undefined ? undefined : points[active];
  const money = (amount: string) => formatWhole(amount, currency, locale);

  function follow(event: PointerEvent<HTMLDivElement>) {
    const box = event.currentTarget.getBoundingClientRect();
    const position = Math.round(((event.clientX - box.left) / box.width) * last);
    setActive(Math.min(Math.max(position, 0), last));
  }

  function step(event: KeyboardEvent<HTMLDivElement>) {
    const move = { ArrowLeft: -1, ArrowRight: 1 }[event.key];
    if (move) {
      event.preventDefault();
      setActive(Math.min(Math.max((active ?? 0) + move, 0), last));
    }
  }

  return (
    <div className="forecast-chart">
      <div
        className="forecast-plot"
        role="slider"
        tabIndex={0}
        aria-label="Expected balance by day"
        aria-valuemin={0}
        aria-valuemax={last}
        aria-valuenow={active ?? 0}
        aria-valuetext={`${describeDay(points[active ?? 0].on, locale, shortDay)}, about ${money(points[active ?? 0].expected.amount)}`}
        onPointerDown={follow}
        onPointerMove={follow}
        onPointerLeave={() => setActive(undefined)}
        onBlur={() => setActive(undefined)}
        onKeyDown={step}
      >
        {scale.ticks.map((tick) => (
          <span key={tick} className={tick === 0 ? 'chart-tick chart-zero' : 'chart-tick'} style={{ top: `${heightOf(tick, scale)}%` }}>
            {formatWhole(String(tick), currency, locale, 'compact')}
          </span>
        ))}
        <svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
          <polygon className="chart-range" points={[...highEdge, ...lowEdge].join(' ')} />
          <polyline className="chart-line" points={line.join(' ')} vectorEffect="non-scaling-stroke" />
        </svg>
        {shown && active !== undefined && (
          <>
            <span className="chart-cursor" style={{ left: `${across(active)}%` }} />
            <span className="chart-dot" style={{ left: `${across(active)}%`, top: `${heightOf(Number(shown.expected.amount), scale)}%` }} />
            <div className="chart-tip" style={active > last / 2 ? { right: `${100 - across(active)}%` } : { left: `${across(active)}%` }}>
              <small>{describeDay(shown.on, locale, shortDay)}</small>
              <strong>{money(shown.expected.amount)}</strong>
              {shown.low.amount !== shown.high.amount && (
                <small>
                  {money(shown.low.amount)} to {money(shown.high.amount)}
                </small>
              )}
            </div>
          </>
        )}
      </div>
      <div className="chart-days" aria-hidden="true">
        {[0, Math.round(last / 2), last].map((index) => (
          <span key={index}>{index === 0 ? 'Today' : describeDay(points[index].on, locale, shortDay)}</span>
        ))}
      </div>
    </div>
  );
}
