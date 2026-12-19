import { PortfolioDto } from '../../core/api/generated/models';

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
