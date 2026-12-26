import { AlertDirection, MoneyDto, PriceAlertDto } from '../api/generated/models';

export type { AlertDirection };

export interface AlertView {
  readonly id: string;
  readonly symbol: string;
  readonly direction: AlertDirection;
  readonly targetPrice: number;
  readonly currency: string;
  readonly createdAt: string;
  /** Null while the alert is active. */
  readonly triggeredAt: string | null;
  readonly triggeredPrice: number | null;
}

/** Adapter: API DTO to view model. */
export function toAlertView(dto: PriceAlertDto): AlertView {
  return {
    id: dto.id,
    symbol: dto.symbol,
    direction: dto.direction,
    targetPrice: dto.targetPrice.amount,
    currency: dto.targetPrice.currency,
    createdAt: dto.createdAt,
    triggeredAt: dto.triggeredAt,
    triggeredPrice: dto.triggeredPrice?.amount ?? null,
  };
}

/** The server's rule: both directions include the target itself. */
export function isReached(direction: AlertDirection, targetPrice: number, price: number): boolean {
  return direction === 'Above' ? price >= targetPrice : price <= targetPrice;
}

/** Ids of the active alerts the prices should have triggered. */
export function dueAlerts(alerts: readonly AlertView[], prices: Readonly<Record<string, MoneyDto>>): string[] {
  return alerts
    .filter((a) => a.triggeredAt === null && a.symbol in prices)
    .filter((a) => isReached(a.direction, a.targetPrice, prices[a.symbol].amount))
    .map((a) => a.id);
}
