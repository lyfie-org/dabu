import type { ForecastPoint } from '../../api';

export type ChartScale = {
  bottom: number;
  top: number;
  ticks: number[];
};

const steps = [1, 2, 2.5, 5, 10];
const wantedTicks = 3;

export function chartScale(points: ForecastPoint[]): ChartScale {
  const lowest = Math.min(...points.map((point) => Number(point.low.amount)));
  const highest = Math.max(...points.map((point) => Number(point.high.amount)));
  const span = highest - lowest || Math.abs(highest) || 1;
  const magnitude = 10 ** Math.floor(Math.log10(span / wantedTicks));
  const step = magnitude * (steps.find((candidate) => candidate * magnitude >= span / wantedTicks) ?? 10);
  const bottom = Math.floor(lowest / step) * step;
  const top = Math.max(Math.ceil(highest / step) * step, bottom + step);
  const ticks = Array.from({ length: Math.round((top - bottom) / step) + 1 }, (_, index) => bottom + index * step);
  return { bottom, top, ticks };
}

export function heightOf(amount: number, { bottom, top }: ChartScale): number {
  return ((top - amount) / (top - bottom)) * 100;
}
