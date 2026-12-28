import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AlertView } from '../../core/alerts/alert.model';
import { AlertStore } from '../../core/alerts/alert.store';
import { ApiError } from '../../core/http/api-error';
import { PriceStore } from '../../core/market/price.store';
import { ToastService } from '../../core/ui/toast.service';
import { PortfolioApi } from '../portfolios/portfolio.api';
import { AlertsPage } from './alerts.page';

const alert: AlertView = {
  id: 'a-1',
  symbol: 'MSFT',
  direction: 'Above',
  targetPrice: 430,
  currency: 'USD',
  createdAt: '2026-12-26T10:00:00Z',
  triggeredAt: null,
  triggeredPrice: null,
};

describe('AlertsPage', () => {
  let fixture: ComponentFixture<AlertsPage>;
  let store: ReturnType<typeof fakeStore>;
  let live: ReturnType<typeof fakePrices>;

  const fakeStore = () => ({
    alerts: signal<readonly AlertView[] | null>([]),
    failed: signal(false),
    create: vi.fn().mockReturnValue(of(alert)),
    remove: vi.fn().mockReturnValue(of(undefined)),
    reload: vi.fn(),
  });
  const fakePrices = () => ({
    prices: signal<Record<string, { amount: number; currency: string }>>({}),
    receivedAt: signal<number | null>(null),
  });

  beforeEach(async () => {
    store = fakeStore();
    live = fakePrices();
    const instruments = [{ symbol: 'MSFT', name: 'Microsoft Corp.', referencePrice: 420, currency: 'USD' }];
    TestBed.configureTestingModule({
      providers: [
        { provide: AlertStore, useValue: store },
        { provide: PriceStore, useValue: live },
        { provide: PortfolioApi, useValue: { instruments: () => of(instruments) } },
      ],
    });
    fixture = TestBed.createComponent(AlertsPage);
    await fixture.whenStable();
  });

  const root = () => fixture.nativeElement as HTMLElement;

  async function set(selector: string, value: string): Promise<void> {
    const element = root().querySelector<HTMLInputElement | HTMLSelectElement>(selector)!;
    element.value = value;
    element.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function submit(): Promise<void> {
    root().querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  async function show(...alerts: AlertView[]): Promise<void> {
    store.alerts.set(alerts);
    await fixture.whenStable();
  }

  it('creates an alert and keeps the instrument for the next one', async () => {
    await set('#alert-symbol', 'MSFT');
    await set('#alert-direction', 'Below');
    await set('#alert-price', '410.5');
    await submit();

    expect(store.create).toHaveBeenCalledExactlyOnceWith({ symbol: 'MSFT', direction: 'Below', targetPrice: 410.5 });
    expect(root().querySelector<HTMLSelectElement>('#alert-symbol')?.value).toBe('MSFT');
    expect(root().querySelector<HTMLInputElement>('#alert-price')?.value).toBe('');
    expect(root().querySelector('.field-error')).toBeNull();
  });

  it('asks for the missing fields', async () => {
    await submit();

    expect(store.create).not.toHaveBeenCalled();
    expect(root().textContent).toContain('Choose an instrument.');
    expect(root().textContent).toContain('Enter a price.');
  });

  it('refuses a level the live price has already reached', async () => {
    await set('#alert-symbol', 'MSFT');
    await set('#alert-price', '425');
    live.prices.set({ MSFT: { amount: 426, currency: 'USD' } });
    live.receivedAt.set(Date.now() + 1);
    await fixture.whenStable();
    await submit();

    expect(store.create).not.toHaveBeenCalled();
    expect(root().textContent).toContain('The price has already reached this level.');
  });

  it('shows a rule the server enforces, such as the cap, and field errors on their field', async () => {
    await set('#alert-symbol', 'MSFT');
    await set('#alert-price', '430');
    store.create.mockReturnValueOnce(throwError(() => new ApiError(422, 'alert.limit_reached', 'Delete one first.')));
    await submit();
    expect(root().querySelector('.form-error')?.textContent).toContain('Delete one first.');

    store.create.mockReturnValueOnce(
      throwError(() => new ApiError(400, 'validation_failed', 'Invalid.', { targetPrice: ['Too precise.'] })),
    );
    await submit();
    expect(root().querySelector('.field-error')?.textContent).toContain('Too precise.');
    expect(root().querySelector('.form-error')).toBeNull();
  });

  it('says in words which alerts are active and which triggered, and at what price', async () => {
    await show(alert, { ...alert, id: 'a-2', triggeredAt: '2026-12-26T10:05:00Z', triggeredPrice: 430.12 });

    const [first, second] = [...root().querySelectorAll('.entries li')].map((li) => li.textContent);
    expect(first).toContain('Active');
    expect(first).toContain('MSFT above $430.00');
    expect(second).toContain('Triggered');
    expect(second).toContain('Reached $430.12');
  });

  it('treats deleting an alert that is already gone as done', async () => {
    await show(alert);
    store.remove.mockReturnValue(throwError(() => new ApiError(404, 'alert.not_found', 'Not found.')));
    root().querySelector<HTMLButtonElement>('.entries button')!.click();
    await fixture.whenStable();

    expect(store.remove).toHaveBeenCalledWith('a-1');
    expect(store.reload).toHaveBeenCalled();
    expect(TestBed.inject(ToastService).toasts()).toEqual([]);
  });
});
