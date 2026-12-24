import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { Observable, of, Subject, throwError } from 'rxjs';
import { SessionRefresher } from '../auth/session-refresher';
import { SessionStore } from '../auth/session.store';
import { tokenResponse } from '../auth/testing';
import { ConnectionEvent, PriceConnection } from './price-connection';
import { backoffDelay } from './price-stream';
import { PriceTick } from './price.model';
import { PriceStore } from './price.store';

const tick = (amount: number, symbol = 'MSFT'): PriceTick => ({
  at: '2026-12-24T10:00:00Z',
  prices: [{ symbol, price: { amount, currency: 'USD' } }],
});

describe('backoffDelay', () => {
  it('doubles up to 30 seconds', () => {
    const longest = [0, 1, 2, 3, 4, 5, 50].map((failures) => backoffDelay(failures, () => 1));

    expect(longest).toEqual([1_000, 2_000, 4_000, 8_000, 16_000, 30_000, 30_000]);
  });

  it('spreads clients over the upper half of the delay', () => {
    expect(backoffDelay(2, () => 0)).toBe(2_000);
    expect(backoffDelay(2, () => 0.5)).toBe(3_000);
  });
});

describe('price stream', () => {
  /** One entry per connection attempt, newest last. */
  let attempts: { token: string; events: Subject<ConnectionEvent> }[];
  let closed: number;
  let refresh: ReturnType<typeof vi.fn<() => Observable<boolean>>>;
  let session: InstanceType<typeof SessionStore>;
  let store: InstanceType<typeof PriceStore>;

  beforeEach(() => {
    vi.useFakeTimers();
    vi.spyOn(Math, 'random').mockReturnValue(1); // The longest delay: exactly 1, 2, 4… seconds.
    attempts = [];
    closed = 0;
    refresh = vi.fn();
    const open = (token: string) =>
      new Observable<ConnectionEvent>((subscriber) => {
        const events = new Subject<ConnectionEvent>();
        attempts.push({ token, events });
        const subscription = events.subscribe(subscriber);
        return () => {
          closed++;
          subscription.unsubscribe();
        };
      });
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: PriceConnection, useValue: { open } },
        { provide: SessionRefresher, useValue: { refresh } },
      ],
    });
    session = TestBed.inject(SessionStore);
    store = TestBed.inject(PriceStore);
    session.signIn(tokenResponse('token-1'));
    store.follow('user-1');
  });

  afterEach(() => {
    store.follow(null);
    vi.useRealTimers();
    vi.restoreAllMocks();
  });

  const latest = () => attempts[attempts.length - 1];
  const connect = () => latest().events.next({ kind: 'open' });
  const receive = (value: PriceTick) => latest().events.next({ kind: 'tick', tick: value });
  const drop = () => latest().events.error(new Error('dropped'));

  it('goes from connecting to live and keeps the latest price of each instrument', () => {
    expect(store.status()).toBe('connecting');
    connect();
    receive(tick(420));
    receive(tick(190, 'AAPL'));
    receive(tick(421.5));

    expect(store.status()).toBe('live');
    expect(store.prices()).toEqual({
      MSFT: { amount: 421.5, currency: 'USD' },
      AAPL: { amount: 190, currency: 'USD' },
    });
    expect(refresh).not.toHaveBeenCalled();
  });

  it('waits longer after each failure and says offline once down for 10 seconds', () => {
    const statuses = [1_000, 2_000, 4_000, 8_000, 16_000].map((delay, index) => {
      drop();
      const shown = store.status();
      vi.advanceTimersByTime(delay - 1);
      expect(attempts).toHaveLength(index + 1);
      vi.advanceTimersByTime(1);
      expect(attempts).toHaveLength(index + 2);
      return shown;
    });

    expect(statuses).toEqual(['reconnecting', 'reconnecting', 'reconnecting', 'reconnecting', 'offline']);
  });

  it('recovers: keeps the last prices meanwhile, and a new price resets the delay', () => {
    connect();
    receive(tick(420));
    drop();
    vi.advanceTimersByTime(1_000);
    drop();
    vi.advanceTimersByTime(2_000);
    expect(store.prices()['MSFT'].amount).toBe(420);

    connect();
    receive(tick(422));
    expect(store.status()).toBe('live');

    drop();
    vi.advanceTimersByTime(1_000);
    expect(attempts).toHaveLength(4);
  });

  it('keeps backing off when the server accepts connections but drops them before a price', () => {
    connect();
    drop();
    vi.advanceTimersByTime(1_000);
    connect();
    drop();
    vi.advanceTimersByTime(1_999);

    expect(attempts).toHaveLength(2);
  });

  it('gives up on a connection that never opens', () => {
    vi.advanceTimersByTime(10_000);
    expect(closed).toBe(1);
    expect(store.status()).toBe('reconnecting');

    vi.advanceTimersByTime(1_000 + 10_000);
    expect(closed).toBe(2);
    expect(store.status()).toBe('offline');
  });

  it('retries at once when the browser is back online', () => {
    drop();
    window.dispatchEvent(new Event('online'));

    expect(attempts).toHaveLength(2);
  });

  it('gets a fresh token before reconnecting when the old one has expired', () => {
    refresh.mockImplementation(() => {
      session.signIn(tokenResponse('token-2'));
      return of(true);
    });
    connect();
    receive(tick(420));
    vi.advanceTimersByTime(600_000);
    drop();
    expect(refresh).not.toHaveBeenCalled();
    vi.advanceTimersByTime(1_000);

    expect(refresh).toHaveBeenCalledOnce();
    expect(attempts.map((a) => a.token)).toEqual(['token-1', 'token-2']);
  });

  it('keeps retrying, still signed in, while the server cannot refresh the token', () => {
    refresh.mockReturnValue(throwError(() => new Error('unavailable')));
    vi.advanceTimersByTime(600_000);
    const before = refresh.mock.calls.length;
    vi.advanceTimersByTime(60_000);

    expect(refresh.mock.calls.length - before).toBe(2);
    expect(session.isSignedIn()).toBe(true);
    expect(store.status()).toBe('offline');
  });

  it('sends the user to sign in when the session has ended', () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    refresh.mockReturnValue(of(false));
    connect();
    vi.advanceTimersByTime(600_000);
    drop();
    vi.advanceTimersByTime(1_000);

    expect(navigate).toHaveBeenCalledWith(['/login'], expect.objectContaining({ queryParams: expect.any(Object) }));
    expect(attempts).toHaveLength(1);
  });

  it('closes the connection and forgets prices on sign-out', () => {
    connect();
    receive(tick(420));
    store.follow(null);

    expect(closed).toBe(1);
    expect(store.status()).toBe('idle');
    expect(store.prices()).toEqual({});
  });

  it('does not reconnect after sign-out, even when a retry was waiting', () => {
    drop();
    store.follow(null);
    vi.advanceTimersByTime(3_600_000);

    expect(attempts).toHaveLength(1);
    expect(refresh).not.toHaveBeenCalled();
  });
});
