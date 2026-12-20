import { PositionView } from './portfolio.adapter';
import { filterPositions, nextSort, sortPositions, totalPositions, valuePosition } from './positions';

const position = (symbol: string, quantity: number, averageCost: number, marketPrice: number): PositionView => ({
  symbol,
  quantity,
  reservedQuantity: 0,
  availableQuantity: quantity,
  averageCost,
  marketPrice,
});

describe('positions', () => {
  const rows = [position('MSFT', 10, 400, 420), position('AAPL', 5, 240, 230), position('NVDA', 20, 135, 135)].map(
    valuePosition,
  );

  it('values a position at the market price', () => {
    const msft = rows[0];
    expect(msft.marketValue).toBe(4200);
    expect(msft.costBasis).toBe(4000);
    expect(msft.unrealisedPnl).toBe(200);
    expect(msft.unrealisedPnlRatio).toBeCloseTo(0.05);
  });

  it('shows a loss as a negative P&L and avoids floating-point noise', () => {
    expect(rows[1].unrealisedPnl).toBe(-50);
    expect(valuePosition(position('X', 3, 0.1, 0.2)).unrealisedPnl).toBe(0.3);
  });

  it('filters by symbol, ignoring case and spaces', () => {
    expect(filterPositions(rows, ' ms ').map((r) => r.symbol)).toEqual(['MSFT']);
    expect(filterPositions(rows, '')).toHaveLength(3);
  });

  it('sorts by any column and breaks ties by symbol', () => {
    expect(sortPositions(rows, { key: 'unrealisedPnl', direction: 'desc' }).map((r) => r.symbol)).toEqual([
      'MSFT',
      'NVDA',
      'AAPL',
    ]);
    expect(sortPositions(rows, { key: 'symbol', direction: 'asc' }).map((r) => r.symbol)).toEqual(['AAPL', 'MSFT', 'NVDA']);
    const tied = [position('B', 1, 1, 1), position('A', 1, 1, 1)].map(valuePosition);
    expect(sortPositions(tied, { key: 'quantity', direction: 'desc' }).map((r) => r.symbol)).toEqual(['A', 'B']);
  });

  it('totals value and P&L across all positions', () => {
    expect(totalPositions(rows)).toEqual({ marketValue: 8050, costBasis: 7900, unrealisedPnl: 150 });
  });

  it('flips direction on the active column and starts numbers high-to-low', () => {
    expect(nextSort({ key: 'symbol', direction: 'asc' }, 'symbol')).toEqual({ key: 'symbol', direction: 'desc' });
    expect(nextSort({ key: 'symbol', direction: 'asc' }, 'marketValue')).toEqual({ key: 'marketValue', direction: 'desc' });
  });
});
