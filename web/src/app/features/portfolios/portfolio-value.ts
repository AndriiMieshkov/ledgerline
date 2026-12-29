import { PortfolioDetail, PositionView } from './portfolio.adapter';
import { totalPositions, valuePosition } from './positions';

const cents = (value: number): number => Math.round(value * 100) / 100;

/** Cash plus every position at its market price. Reserved cash is still owned, so it counts. */
export function totalValue(portfolio: Pick<PortfolioDetail, 'cash'>, positions: readonly PositionView[]): number {
  return cents(portfolio.cash + totalPositions(positions.map(valuePosition)).marketValue);
}

/** One part of a portfolio. `slot` picks its colour; cash has none and is always drawn neutral. */
export interface AllocationPart {
  readonly label: string;
  readonly value: number;
  /** Fraction of the whole, 0 to 1. */
  readonly share: number;
  readonly slot: number | null;
}

/** There are eight distinguishable colours; with more holdings the smallest share the last one. */
export const COLOUR_SLOTS = 8;

/**
 * Splits a portfolio into its holdings and cash. Holdings are in symbol order, not by size, so parts
 * neither swap places nor change colour while prices move.
 */
export function allocate(cash: number, positions: readonly PositionView[]): readonly AllocationPart[] {
  const held = positions.map(valuePosition).filter((position) => position.marketValue > 0);
  const shown =
    held.length <= COLOUR_SLOTS
      ? held
      : [...held]
          .sort((a, b) => b.costBasis - a.costBasis || a.symbol.localeCompare(b.symbol))
          .slice(0, COLOUR_SLOTS - 1);
  const parts = [...shown]
    .sort((a, b) => a.symbol.localeCompare(b.symbol))
    .map((position) => ({ label: position.symbol, value: position.marketValue }));

  const invested = cents(held.reduce((sum, position) => sum + position.marketValue, 0));
  if (shown.length < held.length) {
    parts.push({ label: 'Other', value: cents(invested - parts.reduce((sum, part) => sum + part.value, 0)) });
  }

  const total = cents(invested + cash);
  if (total <= 0) {
    return [];
  }

  const withShare = parts.map((part, slot) => ({ ...part, share: part.value / total, slot }));
  return cash > 0 ? [...withShare, { label: 'Cash', value: cash, share: cash / total, slot: null }] : withShare;
}
