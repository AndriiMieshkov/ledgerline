import { MoneyDto } from '../../core/api/generated/models';
import { OrderView } from '../portfolios/portfolio.adapter';

/** A fill can lose a race and be retried on the next tick; after this many tries stop asking. */
const MAX_CHECKS = 3;

/** The server's rule: a buy fills at or below its limit, a sell at or above it. */
export function isMarketable(order: OrderView, price: number): boolean {
  return (
    order.isOpen &&
    order.limitPrice !== null &&
    (order.side === 'Buy' ? price <= order.limitPrice : price >= order.limitPrice)
  );
}

/**
 * Decides when a tick is worth a request. The server saves a tick's fills before it publishes the
 * prices, so an order still shown as open at a price that fills it is out of date.
 */
export class FillWatch {
  private lastTick: number | null = null;
  private readonly checks = new Map<string, number>();

  shouldRefresh(
    orders: readonly OrderView[],
    prices: Readonly<Record<string, MoneyDto>>,
    tick: number | null,
  ): boolean {
    const due = orders.filter((o) => o.symbol in prices && isMarketable(o, prices[o.symbol].amount)).map((o) => o.id);
    for (const id of this.checks.keys()) {
      if (!due.includes(id)) {
        this.checks.delete(id);
      }
    }

    if (tick === null || tick === this.lastTick) {
      return false; // Already asked for this tick; the reloaded orders bring us back here.
    }

    const fresh = due.filter((id) => (this.checks.get(id) ?? 0) < MAX_CHECKS);
    if (fresh.length === 0) {
      return false;
    }

    this.lastTick = tick;
    fresh.forEach((id) => this.checks.set(id, (this.checks.get(id) ?? 0) + 1));
    return true;
  }
}
