import { PositionView } from './portfolio.adapter';

/** A position with its value and profit or loss at the current market price. */
export interface ValuedPosition extends PositionView {
  readonly marketValue: number;
  readonly costBasis: number;
  readonly unrealisedPnl: number;
  /** Fraction of the cost basis (0.05 = +5%); 0 when the cost basis is 0. */
  readonly unrealisedPnlRatio: number;
}

export type PositionSortKey = 'symbol' | 'quantity' | 'marketValue' | 'unrealisedPnl';
export type SortDirection = 'asc' | 'desc';

export interface PositionSort {
  readonly key: PositionSortKey;
  readonly direction: SortDirection;
}

export interface PositionTotals {
  readonly marketValue: number;
  readonly costBasis: number;
  readonly unrealisedPnl: number;
}

/** Rounds to cents for display maths; the server keeps 4 decimal places. */
const cents = (value: number): number => Math.round(value * 100) / 100;

export function valuePosition(position: PositionView): ValuedPosition {
  const marketValue = cents(position.quantity * position.marketPrice);
  const costBasis = cents(position.quantity * position.averageCost);
  const unrealisedPnl = cents(marketValue - costBasis);
  return {
    ...position,
    marketValue,
    costBasis,
    unrealisedPnl,
    unrealisedPnlRatio: costBasis === 0 ? 0 : unrealisedPnl / costBasis,
  };
}

export function filterPositions(rows: readonly ValuedPosition[], text: string): readonly ValuedPosition[] {
  const needle = text.trim().toUpperCase();
  return needle ? rows.filter((row) => row.symbol.includes(needle)) : rows;
}

export function sortPositions(rows: readonly ValuedPosition[], sort: PositionSort): ValuedPosition[] {
  const sign = sort.direction === 'asc' ? 1 : -1;
  return [...rows].sort((a, b) => {
    const byKey =
      sort.key === 'symbol' ? a.symbol.localeCompare(b.symbol) : (a[sort.key] as number) - (b[sort.key] as number);
    // Ties fall back to the symbol so the order is stable whatever the key.
    return byKey === 0 ? a.symbol.localeCompare(b.symbol) : sign * byKey;
  });
}

export function totalPositions(rows: readonly ValuedPosition[]): PositionTotals {
  const marketValue = cents(rows.reduce((sum, row) => sum + row.marketValue, 0));
  const costBasis = cents(rows.reduce((sum, row) => sum + row.costBasis, 0));
  return { marketValue, costBasis, unrealisedPnl: cents(marketValue - costBasis) };
}

/** Clicking the active column flips its direction; a new column starts with its natural direction. */
export function nextSort(current: PositionSort, key: PositionSortKey): PositionSort {
  if (current.key === key) {
    return { key, direction: current.direction === 'asc' ? 'desc' : 'asc' };
  }

  return { key, direction: key === 'symbol' ? 'asc' : 'desc' };
}
