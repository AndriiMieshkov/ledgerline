import { OrderView } from '../portfolios/portfolio.adapter';

export interface OrderDay {
  /** Local midnight, in milliseconds since the epoch. */
  readonly date: number;
  /** Set for the two days people name instead of dating. */
  readonly name: 'today' | 'yesterday' | null;
  readonly orders: readonly OrderView[];
}

/** Splits orders into the reader's calendar days, keeping their order. */
export function groupByDay(orders: readonly OrderView[], now: Date): readonly OrderDay[] {
  const days: { date: number; name: OrderDay['name']; orders: OrderView[] }[] = [];
  for (const order of orders) {
    const at = new Date(order.createdAt);
    const date = midnight(at, 0);
    if (days.at(-1)?.date !== date) {
      const name = date === midnight(now, 0) ? 'today' : date === midnight(now, -1) ? 'yesterday' : null;
      days.push({ date, name, orders: [] });
    }

    days[days.length - 1].orders.push(order);
  }

  return days;
}

/** By calendar, not by 24 hours: a day is 23 or 25 hours long when the clocks change. */
function midnight(at: Date, days: number): number {
  return new Date(at.getFullYear(), at.getMonth(), at.getDate() + days).getTime();
}
