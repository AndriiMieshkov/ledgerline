import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { ConnectionStatus } from '../market/price.model';
import { PriceStore } from '../market/price.store';
import { ToastService } from '../ui/toast.service';
import { AlertApi } from './alert.api';
import { AlertView, dueAlerts } from './alert.model';
import { AlertStore } from './alert.store';

const active: AlertView = {
  id: 'a-1',
  symbol: 'MSFT',
  direction: 'Above',
  targetPrice: 430,
  currency: 'USD',
  createdAt: '2026-12-26T10:00:00Z',
  triggeredAt: null,
  triggeredPrice: null,
};
const triggered: AlertView = { ...active, triggeredAt: '2026-12-26T10:05:00Z', triggeredPrice: 430.12 };
const usd = (amount: number) => ({ amount, currency: 'USD' });

describe('dueAlerts', () => {
  it.each([
    ['Above', 429.99, false],
    ['Above', 430, true],
    ['Below', 430.01, false],
    ['Below', 430, true],
  ] as const)('%s 430 at %d: %s', (direction, price, expected) => {
    expect(dueAlerts([{ ...active, direction }], { MSFT: usd(price) })).toEqual(expected ? ['a-1'] : []);
  });

  it('skips triggered alerts and instruments without a price', () => {
    expect(dueAlerts([triggered], { MSFT: usd(500) })).toEqual([]);
    expect(dueAlerts([active], { AAPL: usd(500) })).toEqual([]);
  });
});

describe('AlertStore', () => {
  const api = { list: vi.fn(), create: vi.fn(), delete: vi.fn() };
  let live: {
    status: ReturnType<typeof signal<ConnectionStatus>>;
    prices: ReturnType<typeof signal<Record<string, ReturnType<typeof usd>>>>;
    receivedAt: ReturnType<typeof signal<number | null>>;
  };
  let store: InstanceType<typeof AlertStore>;

  beforeEach(() => {
    live = { status: signal<ConnectionStatus>('live'), prices: signal({}), receivedAt: signal<number | null>(null) };
    api.list.mockReset().mockReturnValue(of([active]));
    api.create.mockReset();
    api.delete.mockReset();
    TestBed.configureTestingModule({
      providers: [
        { provide: AlertApi, useValue: api },
        { provide: PriceStore, useValue: live },
      ],
    });
    store = TestBed.inject(AlertStore);
  });

  const toasts = () =>
    TestBed.inject(ToastService)
      .toasts()
      .map((t) => t.message);

  function tick(price: number): void {
    live.prices.set({ MSFT: usd(price) });
    live.receivedAt.update((at) => (at ?? 0) + 1);
    TestBed.tick();
  }

  it('asks the server only when a price reaches an active alert, then announces it once', () => {
    store.follow('user-1');
    tick(425);
    expect(api.list).toHaveBeenCalledTimes(1);

    api.list.mockReturnValue(of([triggered]));
    tick(430.12);
    tick(431);

    expect(api.list).toHaveBeenCalledTimes(2);
    expect(store.alerts()).toEqual([triggered]);
    expect(toasts()).toEqual(['MSFT reached $430.12 (your alert: above $430.00).']);
  });

  it('does not announce alerts that had already triggered when the app opened', () => {
    api.list.mockReturnValue(of([triggered]));
    store.follow('user-1');

    expect(toasts()).toEqual([]);
  });

  it('catches up after a reconnect', () => {
    store.follow('user-1');
    live.status.set('offline');
    TestBed.tick();
    api.list.mockReturnValue(of([triggered]));
    live.status.set('live');
    TestBed.tick();

    expect(toasts()).toHaveLength(1);
  });

  it('announces an alert that triggers right after it was created', () => {
    api.list.mockReturnValue(of([]));
    store.follow('user-1');
    api.create.mockReturnValue(of(active));
    api.list.mockReturnValue(of([triggered]));
    store.create({ symbol: 'MSFT', direction: 'Above', targetPrice: 430 }).subscribe();

    expect(toasts()).toHaveLength(1);
  });

  it('does not bring a deleted alert back from an older answer', () => {
    store.follow('user-1');
    const slow = new Subject<AlertView[]>();
    api.list.mockReturnValueOnce(slow).mockReturnValue(of([]));
    store.reload();
    api.delete.mockReturnValue(of(undefined));
    store.remove('a-1').subscribe();
    slow.next([active]);

    expect(store.alerts()).toEqual([]);
  });

  it('keeps the alerts it has when a reload fails, and reports only a failed first load', () => {
    api.list.mockReturnValueOnce(throwError(() => new Error('down')));
    store.follow('user-1');
    expect(store.failed()).toBe(true);

    store.reload();
    api.list.mockReturnValueOnce(throwError(() => new Error('down')));
    store.reload();

    expect(store.failed()).toBe(false);
    expect(store.alerts()).toEqual([active]);
  });

  it('forgets everything on sign-out and stops asking', () => {
    store.follow('user-1');
    store.follow(null);
    tick(500);
    store.reload();

    expect(store.alerts()).toBeNull();
    expect(api.list).toHaveBeenCalledTimes(1);
  });
});
