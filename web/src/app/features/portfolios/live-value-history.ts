import { computed, effect, inject, linkedSignal, Signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ValueRange } from '../../core/api/generated/models';
import { PriceStore } from '../../core/market/price.store';
import { onReconnect } from '../../core/market/tick-watch';
import { changeOver, extend, RANGE_LENGTH, ValueChange, ValueHistory, withCurrent } from './charts/value-series';
import { PortfolioApi } from './portfolio.api';

export interface RangeChange extends ValueChange {
  readonly range: ValueRange;
  /** False while a portfolio is younger than the range. */
  readonly isWholeRange: boolean;
}

interface Source {
  readonly portfolioId: Signal<string>;
  readonly range: Signal<ValueRange>;
  /** The portfolio's value now, and when that was current (milliseconds since the epoch). */
  readonly total: Signal<number>;
  readonly pricedAt: Signal<number>;
}

interface Loaded {
  readonly portfolioId: string;
  readonly history: ValueHistory | null;
}

/**
 * A portfolio's value over time: loads the stored history once per range, then continues the line
 * with streamed values, without requests. Call it in an injection context.
 */
export function liveValueHistory({ portfolioId, range, total, pricedAt }: Source) {
  const api = inject(PortfolioApi);

  const loaded = rxResource({
    params: () => ({ portfolioId: portfolioId(), range: range() }),
    stream: ({ params }) => api.valueHistory(params.portfolioId, params.range),
  });

  /** The loaded history, continued by ticks. While another range loads, the previous one stays. */
  const series = linkedSignal<Loaded & { status: string }, Loaded>({
    source: () => ({
      portfolioId: portfolioId(),
      history: loaded.hasValue() ? loaded.value() : null,
      status: loaded.status(),
    }),
    computation: ({ portfolioId: id, history, status }, previous) => {
      const keep = status === 'loading' && previous?.value.portfolioId === id;
      return { portfolioId: id, history: history ?? (keep ? previous.value.history : null) };
    },
  });

  effect(() => {
    const point = { at: pricedAt(), value: total() };
    untracked(() =>
      series.update((current) => (current.history ? { ...current, history: extend(current.history, point) } : current)),
    );
  });

  // The line has a hole where the stream was down; the server kept recording.
  onReconnect(inject(PriceStore).status, () => loaded.reload());

  const points = computed(() => {
    const history = series().history;
    return history ? withCurrent(history.points, { at: pricedAt(), value: total() }) : [];
  });

  const change = computed<RangeChange | null>(() => {
    const over = changeOver(points());
    const history = series().history;
    if (!over || !history) {
      return null;
    }

    const missing = over.since - (pricedAt() - RANGE_LENGTH[history.range]);
    return { ...over, range: history.range, isWholeRange: missing <= 2 * history.stepMs };
  });

  return { points, change, status: loaded.status };
}
