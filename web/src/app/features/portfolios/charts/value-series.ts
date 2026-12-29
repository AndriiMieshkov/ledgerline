import { ValueRange } from '../../../core/api/generated/models';

export interface ValuePoint {
  /** Milliseconds since the epoch. */
  readonly at: number;
  readonly value: number;
}

export interface ValueHistory {
  readonly range: ValueRange;
  readonly stepMs: number;
  /** Oldest first. */
  readonly points: readonly ValuePoint[];
}

const MINUTE = 60_000;
export const RANGE_LENGTH: Readonly<Record<ValueRange, number>> = {
  Hour: 60 * MINUTE,
  Day: 24 * 60 * MINUTE,
  Week: 7 * 24 * 60 * MINUTE,
};

/**
 * Continues a loaded history with a streamed value: a new point once per step, so the chart grows
 * without requests, and points that have left the range are dropped.
 */
export function extend(history: ValueHistory, point: ValuePoint): ValueHistory {
  const last = history.points.at(-1);
  if (last && point.at - last.at < history.stepMs) {
    return history;
  }

  const from = point.at - RANGE_LENGTH[history.range];
  return { ...history, points: [...history.points.filter((p) => p.at >= from), point] };
}

/** The points to draw: the history, ending in the value of this moment. */
export function withCurrent(points: readonly ValuePoint[], current: ValuePoint): readonly ValuePoint[] {
  return [...points.filter((point) => point.at < current.at), current];
}

export interface ValueChange {
  readonly amount: number;
  /** Fraction of the first value; 0 when that was 0. */
  readonly ratio: number;
  readonly since: number;
}

/** Money only enters and leaves through trades at market price, so a change in value is a gain or a loss. */
export function changeOver(points: readonly ValuePoint[]): ValueChange | null {
  const first = points[0];
  const last = points.at(-1);
  if (!first || !last || first === last) {
    return null;
  }

  const amount = Math.round((last.value - first.value) * 100) / 100;
  return { amount, ratio: first.value === 0 ? 0 : amount / first.value, since: first.at };
}

/** Round values (1, 2, 2.5 or 5 times a power of ten) inside the range, about `count` of them. */
export function niceTicks(min: number, max: number, count: number): readonly number[] {
  const rough = (max - min) / count;
  if (!(rough > 0)) {
    return [min];
  }

  const power = 10 ** Math.floor(Math.log10(rough));
  const factors = power >= 10 ? [1, 2, 2.5, 5, 10] : [1, 2, 5, 10];
  const step = factors.map((factor) => factor * power).find((candidate) => candidate >= rough)!;
  const ticks: number[] = [];
  for (let i = Math.ceil(min / step); i * step <= max; i++) {
    ticks.push(Number((i * step).toFixed(2)));
  }

  return ticks;
}

const TIME_STEPS = [5, 10, 15, 30, 60, 120, 180, 360, 720, 1440, 2880].map((minutes) => minutes * MINUTE);

/** Round local times (12:00, 12:15, midnight) inside the span, at most `max` of them. */
export function timeTicks(from: number, to: number, max: number): readonly number[] {
  // Counting in local time puts the ticks of a day on local midnight, not on UTC midnight.
  const offset = new Date(to).getTimezoneOffset() * MINUTE;
  const step = TIME_STEPS.find((candidate) => (to - from) / candidate <= max) ?? TIME_STEPS[TIME_STEPS.length - 1];
  const ticks: number[] = [];
  for (let at = Math.ceil((from - offset) / step) * step + offset; at <= to; at += step) {
    ticks.push(at);
  }

  return ticks;
}

/** Maps points to percentages of the plot: x from the left, y from the top. */
export interface ChartScale {
  readonly min: number;
  readonly max: number;
  readonly x: (at: number) => number;
  readonly y: (value: number) => number;
}

export function scaleFor(points: readonly ValuePoint[]): ChartScale {
  const values = points.map((point) => point.value);
  const low = Math.min(...values);
  const high = Math.max(...values);
  // Room above and below; a flat line (cash only) still gets a range and sits in the middle.
  const margin = (high - low) * 0.12 || Math.max(Math.abs(high) * 0.005, 1);
  const min = low - margin;
  const max = high + margin;
  const start = points[0]?.at ?? 0;
  const span = (points.at(-1)?.at ?? 0) - start || 1;
  return {
    min,
    max,
    x: (at) => ((at - start) / span) * 100,
    y: (value) => ((max - value) / (max - min)) * 100,
  };
}

export function linePath(points: readonly ValuePoint[], scale: ChartScale): string {
  return points
    .map((point, i) => `${i === 0 ? 'M' : 'L'}${scale.x(point.at).toFixed(3)} ${scale.y(point.value).toFixed(3)}`)
    .join('');
}

/** The index of the point closest in time to a position across the plot (0 to 1). */
export function nearest(points: readonly ValuePoint[], fraction: number): number {
  const start = points[0].at;
  const at = start + Math.min(Math.max(fraction, 0), 1) * (points[points.length - 1].at - start);
  const after = points.findIndex((point) => point.at >= at);
  if (after <= 0) {
    return Math.max(after, 0);
  }

  return at - points[after - 1].at < points[after].at - at ? after - 1 : after;
}
