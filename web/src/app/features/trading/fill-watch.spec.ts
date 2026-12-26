import { OrderView } from '../portfolios/portfolio.adapter';
import { FillWatch, isMarketable } from './fill-watch';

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
const msft = (amount: number) => ({ MSFT: { amount, currency: 'USD' } });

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

describe('FillWatch', () => {
  it('asks for nothing while no open order can fill', () => {
    const watch = new FillWatch();

    expect(watch.shouldRefresh([order()], msft(420), 1)).toBe(false);
    expect(watch.shouldRefresh([order({ isOpen: false })], msft(390), 2)).toBe(false);
    expect(watch.shouldRefresh([order({ symbol: 'AAPL' })], msft(390), 3)).toBe(false);
  });

  it('asks once per tick, even when the reloaded order is still open', () => {
    const watch = new FillWatch();

    expect(watch.shouldRefresh([order()], msft(400), 1)).toBe(true);
    expect(watch.shouldRefresh([order({ version: 'v2' })], msft(400), 1)).toBe(false);
    expect(watch.shouldRefresh([order({ version: 'v2' })], msft(399), 2)).toBe(true);
  });

  it('gives up on an order that never fills, until the price leaves and comes back', () => {
    const watch = new FillWatch();
    const asked = [1, 2, 3, 4, 5].map((tick) => watch.shouldRefresh([order()], msft(400), tick));
    expect(asked).toEqual([true, true, true, false, false]);

    expect(watch.shouldRefresh([order()], msft(420), 6)).toBe(false);
    expect(watch.shouldRefresh([order()], msft(400), 7)).toBe(true);
  });
});
