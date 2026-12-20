import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { SessionStore } from '../../core/auth/session.store';
import { tokenResponse } from '../../core/auth/testing';
import { ApiError } from '../../core/http/api-error';
import { OrderView, PortfolioDetail } from '../portfolios/portfolio.adapter';
import { PortfolioApi } from '../portfolios/portfolio.api';
import { PortfolioDetailPage } from './portfolio-detail.page';

const portfolio: PortfolioDetail = {
  id: 'p-1',
  name: 'Growth',
  currency: 'USD',
  cash: 95_800,
  availableCash: 91_800,
  reservedCash: 4_000,
  positionCount: 1,
  maxPositionValue: 25_000,
  positions: [{ symbol: 'MSFT', quantity: 10, reservedQuantity: 0, availableQuantity: 10, averageCost: 420, marketPrice: 420 }],
};
const open: OrderView = {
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
  version: 'AAAAAAAAB9E=',
  isOpen: true,
};

describe('PortfolioDetailPage', () => {
  let fixture: ComponentFixture<PortfolioDetailPage>;
  let api: Record<string, ReturnType<typeof vi.fn>>;

  async function render(roles: string[]): Promise<void> {
    api = {
      get: vi.fn().mockReturnValue(of(portfolio)),
      orders: vi.fn().mockReturnValue(of([open])),
      instruments: vi.fn().mockReturnValue(of([])),
      cancelOrder: vi.fn(),
    };
    await TestBed.configureTestingModule({
      imports: [PortfolioDetailPage],
      providers: [provideRouter([]), { provide: PortfolioApi, useValue: api }],
    }).compileComponents();
    TestBed.inject(SessionStore).signIn(tokenResponse('token', roles));
    fixture = TestBed.createComponent(PortfolioDetailPage);
    fixture.componentRef.setInput('portfolioId', 'p-1');
    await fixture.whenStable();
  }

  const root = () => fixture.nativeElement as HTMLElement;
  const buttons = () => [...root().querySelectorAll('button')].map((b) => b.textContent?.trim());

  it('shows a viewer the portfolio, positions and orders but no ticket or cancel', async () => {
    await render(['viewer']);

    expect(root().querySelector('h1')?.textContent).toBe('Growth');
    expect(root().textContent).toContain('MSFT');
    expect(buttons()).not.toContain('New order');
    expect(buttons()).not.toContain('Cancel');
    expect(root().querySelector('app-order-ticket')).toBeNull();
    expect(api['instruments']).not.toHaveBeenCalled();
  });

  it('lets a trader open the ticket', async () => {
    await render(['trader']);

    root().querySelector<HTMLButtonElement>('.title button')!.click();
    await fixture.whenStable();

    expect(root().querySelector('app-order-ticket')).not.toBeNull();
    expect(api['instruments']).toHaveBeenCalled();
  });

  it('cancels an open order with its version and reloads', async () => {
    await render(['trader']);
    api['cancelOrder'].mockReturnValue(of({ ...open, status: 'Cancelled', isOpen: false }));

    root().querySelector<HTMLButtonElement>('[data-order-id="o-1"] button')!.click();
    await fixture.whenStable();

    expect(api['cancelOrder']).toHaveBeenCalledWith(open);
    expect(api['get']).toHaveBeenCalledTimes(2);
  });

  it('offers a reload when the order changed elsewhere (409)', async () => {
    await render(['trader']);
    api['cancelOrder'].mockReturnValue(throwError(() => new ApiError(409, 'concurrency.conflict', 'Changed.')));

    root().querySelector<HTMLButtonElement>('[data-order-id="o-1"] button')!.click();
    await fixture.whenStable();

    const banner = root().querySelector('.banner');
    expect(banner?.textContent).toContain('changed since it was loaded');
    banner!.querySelector('button')!.click();
    await fixture.whenStable();
    expect(api['orders']).toHaveBeenCalledTimes(2);
    expect(root().querySelector('.banner')).toBeNull();
  });
});
