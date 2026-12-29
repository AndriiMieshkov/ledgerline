import { InstrumentDto, OrderDto, PortfolioDto, PositionDto, ValueHistoryDto } from '../../core/api/generated/models';
import { ValueHistory } from './charts/value-series';

/** What the portfolio screens show. Changes to the API contract stop here, not in templates. */
export interface PortfolioSummary {
  readonly id: string;
  readonly name: string;
  readonly currency: string;
  readonly cash: number;
  readonly availableCash: number;
  readonly reservedCash: number;
  readonly positionCount: number;
}

export interface PositionView {
  readonly symbol: string;
  readonly quantity: number;
  readonly reservedQuantity: number;
  readonly availableQuantity: number;
  readonly averageCost: number;
  readonly marketPrice: number;
}

export interface PortfolioDetail extends PortfolioSummary {
  readonly maxPositionValue: number;
  readonly positions: readonly PositionView[];
}

export type OrderSide = OrderDto['side'];
export type OrderType = OrderDto['type'];
export type OrderStatus = OrderDto['status'];

export interface OrderView {
  readonly id: string;
  readonly symbol: string;
  readonly side: OrderSide;
  readonly type: OrderType;
  readonly quantity: number;
  readonly limitPrice: number | null;
  readonly fillPrice: number | null;
  readonly status: OrderStatus;
  readonly rejectionCode: string | null;
  readonly createdAt: string;
  /** Concurrency token: sent back when cancelling. */
  readonly version: string;
  readonly isOpen: boolean;
}

export interface InstrumentView {
  readonly symbol: string;
  readonly name: string;
  readonly referencePrice: number;
  readonly currency: string;
}

/** Adapter: API DTO to view model. */
export function toPortfolioSummary(dto: PortfolioDto): PortfolioSummary {
  return {
    id: dto.id,
    name: dto.name,
    currency: dto.currency,
    cash: dto.cash.amount,
    availableCash: dto.availableCash.amount,
    reservedCash: dto.reservedCash.amount,
    positionCount: dto.positions.length,
  };
}

export function toPortfolioDetail(dto: PortfolioDto): PortfolioDetail {
  return {
    ...toPortfolioSummary(dto),
    maxPositionValue: dto.maxPositionValue.amount,
    positions: dto.positions.map(toPositionView),
  };
}

function toPositionView(dto: PositionDto): PositionView {
  return {
    symbol: dto.symbol,
    quantity: dto.quantity,
    reservedQuantity: dto.reservedQuantity,
    availableQuantity: dto.availableQuantity,
    averageCost: dto.averageCost.amount,
    marketPrice: dto.marketPrice.amount,
  };
}

export function toValueHistory(dto: ValueHistoryDto): ValueHistory {
  return {
    range: dto.range,
    stepMs: dto.stepMinutes * 60_000,
    points: dto.points.map(({ at, value }) => ({ at: Date.parse(at), value })),
  };
}

export function toOrderView(dto: OrderDto): OrderView {
  return {
    id: dto.id,
    symbol: dto.symbol,
    side: dto.side,
    type: dto.type,
    quantity: dto.quantity,
    limitPrice: dto.limitPrice?.amount ?? null,
    fillPrice: dto.fillPrice?.amount ?? null,
    status: dto.status,
    rejectionCode: dto.rejectionCode,
    createdAt: dto.createdAt,
    version: dto.version,
    isOpen: dto.status === 'New' || dto.status === 'Accepted',
  };
}

export function toInstrumentView(dto: InstrumentDto): InstrumentView {
  return {
    symbol: dto.symbol,
    name: dto.name,
    referencePrice: dto.referencePrice.amount,
    currency: dto.referencePrice.currency,
  };
}
