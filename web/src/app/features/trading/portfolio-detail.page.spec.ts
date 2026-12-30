import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import { SessionStore } from '../../core/auth/session.store';
import { tokenResponse } from '../../core/auth/testing';
import { ApiError } from '../../core/http/api-error';
import { ConnectionStatus } from '../../core/market/price.model';
import { PriceStore } from '../../core/market/price.store';
import { ToastService } from '../../core/ui/toast.service';
import { OrderPage, OrderView, PortfolioDetail } from '../portfolios/portfolio.adapter';
import { PortfolioApi } from '../portfolios/portfolio.api';
import { PortfolioDetailPage } from './portfolio-detail.page';

const portfolio: PortfolioDetail = {
  id: 'p-1',
  name: 'Growth',
  currency: 'USD',
  cash: 95_800,
  availableCash: 91_800,
  reservedCash: 4_000,
  maxPositionValue: 25_000,
  positions: [
    { symbol: 'MSFT', quantity: 10, reservedQuantity: 0, availableQuantity: 10, averageCost: 420, marketPrice: 420 },
  ],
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

const pageOf = (items: OrderView[], page = 1, total = items.length): OrderPage => ({
  items,
  page,
  pageSize: 10,
  total,
});

describe('PortfolioDetailPage', () => {
  let fixture: ComponentFixture<PortfolioDetailPage>;
  let api: Record<string, ReturnType<typeof vi.fn>>;
  let live: ReturnType<typeof fakeStore>;

  const fakeStore = () => ({
    status: signal<ConnectionStatus>('live'),
    prices: signal<Record<string, { amount: number; currency: string }>>({}),
    receivedAt: signal<number | null>(null),
  });

  async function tick(symbol: string, amount: number): Promise<void> {
    live.prices.update((prices) => ({ ...prices, [symbol]: { amount, currency: 'USD' } }));
    live.receivedAt.update((at) => Math.max(Date.now(), at ?? 0) + 1);
    await fixture.whenStable();
  }

  async function render(roles: string[]): Promise<void> {
    live = fakeStore();
    api = {
      get: vi.fn().mockReturnValue(of(portfolio)),
      orders: vi.fn().mockReturnValue(of(pageOf([open]))),
      openOrders: vi.fn().mockReturnValue(of(pageOf([open]))),
      order: vi.fn(),
      instruments: vi.fn().mockReturnValue(of([])),
      cancelOrder: vi.fn(),
      valueHistory: vi.fn().mockReturnValue(of({ range: 'Day', stepMs: 600_000, points: [] })),
    };
    await TestBed.configureTestingModule({
      imports: [PortfolioDetailPage],
      providers: [provideRouter([]), { provide: PortfolioApi, useValue: api }, { provide: PriceStore, useValue: live }],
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

  const filled: OrderView = { ...open, status: 'Filled', isOpen: false, fillPrice: 399 };
  const toasts = () =>
    TestBed.inject(ToastService)
      .toasts()
      .map((t) => t.message);

  it('moves the P&L and totals with a tick, without a request', async () => {
    await render(['viewer']);
    await tick('MSFT', 421.5);

    expect(root().querySelector('[data-symbol="MSFT"]')?.textContent).toContain('$4,215.00');
    expect(root().querySelector('.foot')?.textContent).toContain('$15.00');
    expect(api['get']).toHaveBeenCalledTimes(1);
    expect(api['orders']).toHaveBeenCalledTimes(1);
  });

  it('refreshes orders, cash and positions when a tick fills an open order, and says so', async () => {
    await render(['trader']);
    api['orders'].mockReturnValue(of(pageOf([filled])));
    api['openOrders'].mockReturnValue(of(pageOf([])));
    api['order'].mockReturnValue(of(filled));
    api['get'].mockReturnValue(of({ ...portfolio, reservedCash: 0 }));
    await tick('MSFT', 399);

    expect(root().querySelector('[data-order-id="o-1"]')?.textContent).toContain('Filled');
    expect(toasts()).toEqual(['Buy 10 MSFT filled.']);

    await tick('MSFT', 398);
    expect(api['orders']).toHaveBeenCalledTimes(2);
  });

  const choose = async (filter: string) => {
    root().querySelector<HTMLInputElement>(`app-order-history input[value="${filter}"]`)!.click();
    await fixture.whenStable();
  };
  const paging = (label: string) =>
    [...root().querySelectorAll<HTMLButtonElement>('app-order-history nav button')].find(
      (b) => b.textContent?.trim() === label,
    )!;

  it('notices a fill of an open order that the history does not show', async () => {
    await render(['trader']);
    api['orders'].mockReturnValue(of(pageOf([])));
    await choose('Cancelled');
    api['openOrders'].mockReturnValue(of(pageOf([])));
    api['order'].mockReturnValue(of(filled));
    await tick('MSFT', 399);

    expect(api['order']).toHaveBeenCalledWith('o-1');
    expect(toasts()).toEqual(['Buy 10 MSFT filled.']);
  });

  it('does not call an order filled that was cancelled in another tab', async () => {
    await render(['trader']);
    api['openOrders'].mockReturnValue(of(pageOf([])));
    api['order'].mockReturnValue(of({ ...open, status: 'Cancelled', isOpen: false }));
    await tick('MSFT', 399);

    expect(api['order']).toHaveBeenCalledTimes(1);
    expect(toasts()).toEqual([]);
  });

  it('pages through the API and starts at the first page of another filter', async () => {
    await render(['viewer']);
    api['orders'].mockImplementation((_: string, filter: string, page: number) =>
      of(pageOf([{ ...open, id: `${filter}-${page}` }], page, 12)),
    );
    await choose('Open');
    paging('Older').click();
    await fixture.whenStable();
    expect(api['orders']).toHaveBeenLastCalledWith('p-1', 'Open', 2);
    expect(root().querySelector('[data-order-id="Open-2"]')).not.toBeNull();

    await choose('Filled');
    expect(api['orders']).toHaveBeenLastCalledWith('p-1', 'Filled', 1);
  });

  it('keeps the old page on screen while the next one loads', async () => {
    await render(['viewer']);
    api['orders'].mockReturnValue(new Subject());
    root().querySelector<HTMLInputElement>('app-order-history input[value="Filled"]')!.click();
    TestBed.tick();

    expect(root().querySelector('[data-order-id="o-1"]')).not.toBeNull();
    expect(root().querySelector('[aria-label="Order history"]')?.getAttribute('aria-busy')).toBe('true');
  });

  it('steps back when the last page has emptied out', async () => {
    await render(['viewer']);
    api['orders'].mockImplementation((_: string, __: string, page: number) =>
      of(page > 1 ? pageOf([], page, 10) : pageOf([open], 1, 12)),
    );
    await choose('Open');
    paging('Older').click();
    await fixture.whenStable();

    expect(api['orders']).toHaveBeenLastCalledWith('p-1', 'Open', 1);
    expect(root().querySelector('[data-order-id="o-1"]')).not.toBeNull();
  });

  it('keeps the page and the ticket input when a background refresh fails', async () => {
    await render(['trader']);
    root().querySelector<HTMLButtonElement>('.title button')!.click();
    await fixture.whenStable();
    const quantity = root().querySelector<HTMLInputElement>('#ticket-quantity')!;
    quantity.value = '7';
    quantity.dispatchEvent(new Event('input'));
    api['get'].mockReturnValue(throwError(() => new ApiError(503, 'http.503', 'Down.')));
    await tick('MSFT', 399);

    expect(api['get']).toHaveBeenCalledTimes(2);
    expect(root().querySelector('h1')?.textContent).toBe('Growth');
    expect(root().querySelector<HTMLInputElement>('#ticket-quantity')?.value).toBe('7');
  });

  it('ignores a background refresh that a newer reload has overtaken', async () => {
    await render(['trader']);
    const slow = new Subject<OrderPage>();
    api['orders']
      .mockReturnValueOnce(slow)
      .mockReturnValue(of(pageOf([{ ...open, status: 'Cancelled', isOpen: false }])));
    api['cancelOrder'].mockReturnValue(of(open));
    await tick('MSFT', 399);

    root().querySelector<HTMLButtonElement>('[data-order-id="o-1"] button')!.click();
    await fixture.whenStable();
    slow.next(pageOf([open]));
    slow.complete();
    await fixture.whenStable();

    expect(root().querySelector('[data-order-id="o-1"]')?.textContent).toContain('Cancelled');
  });

  it('refreshes after a reconnect, because orders may have filled meanwhile', async () => {
    await render(['viewer']);
    live.status.set('reconnecting');
    await fixture.whenStable();
    expect(api['orders']).toHaveBeenCalledTimes(1);

    live.status.set('live');
    await fixture.whenStable();
    expect(api['orders']).toHaveBeenCalledTimes(2);
  });

  it('gives the ticket the live price', async () => {
    await render(['trader']);
    api['instruments'].mockReturnValue(
      of([{ symbol: 'MSFT', name: 'Microsoft Corp.', referencePrice: 420, currency: 'USD' }]),
    );
    fixture.destroy();
    fixture = TestBed.createComponent(PortfolioDetailPage);
    fixture.componentRef.setInput('portfolioId', 'p-1');
    await fixture.whenStable();
    root().querySelector<HTMLButtonElement>('.title button')!.click();
    await fixture.whenStable();
    const select = root().querySelector<HTMLSelectElement>('#ticket-symbol')!;
    select.value = 'MSFT';
    select.dispatchEvent(new Event('input'));
    await tick('MSFT', 425);

    expect(root().querySelector('.summary')?.textContent).toContain('$425.00');
    expect(select.value).toBe('MSFT');
  });
});
