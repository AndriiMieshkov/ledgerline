import { OrderView } from '../portfolios/portfolio.adapter';
import { dueOrders, isMarketable } from './marketable';

const order = (change: Partial<OrderView> = {}): OrderView => ({
  id: 'o-1',
  symbol: 'MSFT',
  side: 'Buy',
  type: 'Limit',
  quantity: 10,
  limitPrice: 400,
  fillPrice: null,
  status: 'Accepted',
  rejectionCode: null,
  createdAt: '2026-12-20T10:00:00Z',
  version: 'v',
  isOpen: true,
  ...change,
});

describe('isMarketable', () => {
  it.each([
    ['Buy', 400.01, false],
    ['Buy', 400, true],
    ['Buy', 399, true],
    ['Sell', 399.99, false],
    ['Sell', 400, true],
    ['Sell', 401, true],
  ] as const)('%s with limit 400 at %d: %s', (side, price, expected) => {
    expect(isMarketable(order({ side }), price)).toBe(expected);
  });

  it('is false for an order that is no longer open', () => {
    expect(isMarketable(order({ isOpen: false, status: 'Filled' }), 300)).toBe(false);
  });
});

describe('dueOrders', () => {
  it('lists open orders whose own instrument reached the limit', () => {
    const orders = [
      order({ id: 'due' }),
      order({ id: 'not-reached', limitPrice: 300 }),
      order({ id: 'no-price', symbol: 'AAPL' }),
    ];

    expect(dueOrders(orders, { MSFT: { amount: 390, currency: 'USD' } })).toEqual(['due']);
  });
});
