import { signal } from '@angular/core';
import { ComponentFixture, DeferBlockBehavior, DeferBlockState, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { ConnectionStatus } from '../../core/market/price.model';
import { PriceStore } from '../../core/market/price.store';
import { PortfolioCard } from './portfolio-card';
import { PortfolioDetail } from './portfolio.adapter';
import { PortfolioApi } from './portfolio.api';

const portfolio: PortfolioDetail = {
  id: 'p-1',
  name: 'Growth',
  currency: 'USD',
  cash: 1_000,
  availableCash: 900,
  reservedCash: 100,
  maxPositionValue: 25_000,
  positions: [
    { symbol: 'MSFT', quantity: 10, reservedQuantity: 0, availableQuantity: 10, averageCost: 90, marketPrice: 100 },
  ],
};

describe('PortfolioCard', () => {
  let fixture: ComponentFixture<PortfolioCard>;
  let requestedAt: number;
  const valueHistory = vi.fn();
  const live = {
    status: signal<ConnectionStatus>('live'),
    prices: signal<Record<string, { amount: number; currency: string }>>({}),
    receivedAt: signal<number | null>(null),
  };
  const root = () => fixture.nativeElement as HTMLElement;
  const text = (selector: string) => root().querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();

  beforeEach(async () => {
    requestedAt = Date.now();
    live.prices.set({});
    live.receivedAt.set(null);
    valueHistory
      .mockReset()
      .mockReturnValue(
        of({ range: 'Day', stepMs: 600_000, points: [{ at: requestedAt - 24 * 3_600_000 + 60_000, value: 1_600 }] }),
      );
    await TestBed.configureTestingModule({
      imports: [PortfolioCard],
      providers: [
        provideRouter([]),
        { provide: PortfolioApi, useValue: { valueHistory } },
        { provide: PriceStore, useValue: live },
      ],
      deferBlockBehavior: DeferBlockBehavior.Manual,
    }).compileComponents();
    fixture = TestBed.createComponent(PortfolioCard);
    fixture.componentRef.setInput('portfolio', portfolio);
    fixture.componentRef.setInput('requestedAt', requestedAt);
    await fixture.whenStable();
  });

  it('shows the total and links to the portfolio, without loading history off screen', () => {
    expect(text('.total')).toBe('Total value $2,000.00');
    expect(root().querySelector('a')?.getAttribute('href')).toBe('/portfolios/p-1');
    expect(valueHistory).not.toHaveBeenCalled();
  });

  it('draws the past day once in view and follows ticks without another request', async () => {
    await (await fixture.getDeferBlocks())[0].render(DeferBlockState.Complete);
    await fixture.whenStable();
    expect(text('[data-testid=value-change]')).toBe('▲Up $400.00 (25.00%) past day');
    expect(root().querySelector('path.line')).not.toBeNull();

    live.prices.set({ MSFT: { amount: 50, currency: 'USD' } });
    live.receivedAt.set(requestedAt + 1_000);
    await fixture.whenStable();

    expect(text('.total')).toBe('Total value $1,500.00');
    expect(text('[data-testid=value-change]')).toBe('▼Down $100.00 (6.25%) past day');
    expect(text('.loss')).toBeDefined();
    expect(valueHistory).toHaveBeenCalledTimes(1);
  });
});
