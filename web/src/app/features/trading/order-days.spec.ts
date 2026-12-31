import { OrderView } from '../portfolios/portfolio.adapter';
import { groupByDay } from './order-days';

const order = (id: string, at: Date): OrderView => ({
  id,
  symbol: 'MSFT',
  side: 'Buy',
  type: 'Market',
  quantity: 1,
  limitPrice: null,
  fillPrice: 420,
  status: 'Filled',
  rejectionCode: null,
  createdAt: at.toISOString(),
  version: 'AAAAAAAAB9E=',
  isOpen: false,
});

describe('groupByDay', () => {
  it("splits at the reader's midnight and names today and yesterday", () => {
    const days = groupByDay(
      [
        order('a', new Date(2026, 11, 30, 9, 0)),
        order('b', new Date(2026, 11, 30, 0, 0)),
        order('c', new Date(2026, 11, 29, 23, 59)),
        order('d', new Date(2026, 11, 27, 12, 0)),
      ],
      new Date(2026, 11, 30, 10, 0),
    );

    expect(days.map((day) => [day.name, day.orders.map((o) => o.id)])).toEqual([
      ['today', ['a', 'b']],
      ['yesterday', ['c']],
      [null, ['d']],
    ]);
    expect(days[2].date).toBe(new Date(2026, 11, 27).getTime());
  });

  it('has no days without orders', () => {
    expect(groupByDay([], new Date())).toEqual([]);
  });
});
