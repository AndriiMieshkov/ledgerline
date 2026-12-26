import { MoneyDto } from '../../core/api/generated/models';
import { OrderView } from '../portfolios/portfolio.adapter';

/** The server's rule: a buy fills at or below its limit, a sell at or above it. */
export function isMarketable(order: OrderView, price: number): boolean {
  return (
    order.isOpen &&
    order.limitPrice !== null &&
    (order.side === 'Buy' ? price <= order.limitPrice : price >= order.limitPrice)
  );
}

/** Ids of the orders the prices should have filled. */
export function dueOrders(orders: readonly OrderView[], prices: Readonly<Record<string, MoneyDto>>): string[] {
  return orders.filter((o) => o.symbol in prices && isMarketable(o, prices[o.symbol].amount)).map((o) => o.id);
}
