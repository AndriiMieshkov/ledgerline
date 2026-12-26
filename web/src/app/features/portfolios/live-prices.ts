import { computed, Signal } from '@angular/core';
import { MoneyDto } from '../../core/api/generated/models';

/** The part of `PriceStore` these helpers read. */
export interface LivePrices {
  readonly prices: Signal<Readonly<Record<string, MoneyDto>>>;
  /** When the last tick arrived, on this device's clock. */
  readonly receivedAt: Signal<number | null>;
}

/**
 * Replaces loaded prices with streamed ones as a computed signal, so a tick updates everything
 * derived from it without a request. While the stream is down a reload can be newer than the last
 * tick, so a streamed price counts only if it arrived after the data was requested.
 */
export function withLivePrices<T extends { readonly symbol: string }>(
  items: Signal<readonly T[]>,
  requestedAt: Signal<number>,
  live: LivePrices,
  setPrice: (item: T, price: number) => T,
): Signal<readonly T[]> {
  return computed(() => {
    const receivedAt = live.receivedAt();
    if (receivedAt === null || receivedAt < requestedAt()) {
      return items();
    }

    const prices = live.prices();
    return items().map((item) => {
      const price = prices[item.symbol];
      return price ? setPrice(item, price.amount) : item;
    });
  });
}
