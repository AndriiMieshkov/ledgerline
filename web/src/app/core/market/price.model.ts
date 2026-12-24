import { MoneyDto } from '../api/generated/models';

/** One simulator tick as `PriceHub` sends it (docs/architecture.md, "Live prices"). */
export interface PriceTick {
  readonly at: string;
  readonly prices: readonly { readonly symbol: string; readonly price: MoneyDto }[];
}

export type ConnectionStatus = 'idle' | 'connecting' | 'live' | 'reconnecting' | 'offline';
