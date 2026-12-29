import { CurrencyPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
  WritableSignal,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, defer, EMPTY, exhaustMap, firstValueFrom, forkJoin, Observable, of, Subject, tap } from 'rxjs';
import { SessionStore } from '../../core/auth/session.store';
import { describe } from '../../core/errors/global-error-handler';
import { ApiError } from '../../core/http/api-error';
import { PriceStore } from '../../core/market/price.store';
import { onReconnect, TickWatch } from '../../core/market/tick-watch';
import { ToastService } from '../../core/ui/toast.service';
import { EmptyState } from '../../shared/ui/empty-state';
import { LoadingState } from '../../shared/ui/loading-state';
import { withLivePrices } from '../portfolios/live-prices';
import { OrderView } from '../portfolios/portfolio.adapter';
import { PortfolioApi } from '../portfolios/portfolio.api';
import { PortfolioDashboard } from '../portfolios/portfolio-dashboard';
import { PositionsTable } from '../portfolios/positions-table';
import { totalPositions, valuePosition } from '../portfolios/positions';
import { dueOrders } from './marketable';
import { OrderHistory } from './order-history';
import { OrderTicket } from './order-ticket';

/**
 * Smart component for one portfolio: loads the portfolio, its orders and (for traders) the
 * instruments, and reloads them after every change. Streamed prices update the page in place; the
 * portfolio and orders are fetched again only when a tick filled an order. The ticket only exists for traders; the API
 * enforces the same rule.
 */
@Component({
  selector: 'app-portfolio-detail-page',
  imports: [
    CurrencyPipe,
    RouterLink,
    EmptyState,
    LoadingState,
    OrderHistory,
    OrderTicket,
    PortfolioDashboard,
    PositionsTable,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './portfolio-detail.page.html',
  styleUrl: './portfolio-detail.page.scss',
})
export class PortfolioDetailPage {
  /** From the route (component input binding). */
  readonly portfolioId = input.required<string>();

  private readonly api = inject(PortfolioApi);
  private readonly session = inject(SessionStore);
  private readonly toasts = inject(ToastService);
  private readonly live = inject(PriceStore);

  protected readonly canTrade = computed(() => this.session.roles().includes('trader'));
  protected readonly ticketOpen = signal(false);
  protected readonly stale = signal(false);
  protected readonly cancelling = signal<string | null>(null);

  private readonly portfolioRequestedAt = signal(0);
  private readonly instrumentsRequestedAt = signal(0);

  protected readonly portfolio = rxResource({
    params: () => this.portfolioId(),
    stream: ({ params }) => this.timed(this.api.get(params), this.portfolioRequestedAt),
  });

  protected readonly orders = rxResource({
    params: () => this.portfolioId(),
    stream: ({ params }) => this.api.orders(params),
  });

  protected readonly instruments = rxResource({
    params: () => this.canTrade(),
    stream: ({ params }) => (params ? this.timed(this.api.instruments(), this.instrumentsRequestedAt) : of([])),
  });

  protected readonly livePositions = withLivePrices(
    computed(() => (this.portfolio.hasValue() ? this.portfolio.value().positions : [])),
    this.portfolioRequestedAt,
    this.live,
    (position, marketPrice) => ({ ...position, marketPrice }),
  );

  /** When the prices behind the positions were current, on this device's clock. */
  protected readonly pricedAt = computed(() => Math.max(this.live.receivedAt() ?? 0, this.portfolioRequestedAt()));
  protected readonly unrealisedPnl = computed(
    () => totalPositions(this.livePositions().map(valuePosition)).unrealisedPnl,
  );

  protected readonly liveInstruments = withLivePrices(
    computed(() => (this.instruments.hasValue() ? this.instruments.value() : [])),
    this.instrumentsRequestedAt,
    this.live,
    (instrument, referencePrice) => ({ ...instrument, referencePrice }),
  );

  private readonly fills = new TickWatch();
  private readonly refreshes = new Subject<void>();
  /** Counts reloads the user caused; a background refresh that started before one is outdated. */
  private reloads = 0;

  constructor() {
    this.refreshes
      .pipe(
        exhaustMap(() => this.refreshQuietly()),
        takeUntilDestroyed(),
      )
      .subscribe();

    effect(() => {
      const orders = this.orders.hasValue() ? this.orders.value() : [];
      if (this.fills.shouldAsk(dueOrders(orders, this.live.prices()), this.live.receivedAt())) {
        untracked(() => this.refreshes.next());
      }
    });

    // Orders may have filled while the stream was down, at a price this page never saw.
    onReconnect(this.live.status, () => this.refreshes.next());
  }

  protected reload(): void {
    this.reloads++;
    this.stale.set(false);
    this.portfolio.reload();
    this.orders.reload();
  }

  protected openTicket(): void {
    this.ticketOpen.set(true);
  }

  protected onPlaced(): void {
    this.reload();
  }

  protected async cancel(order: OrderView): Promise<void> {
    this.cancelling.set(order.id);
    try {
      await firstValueFrom(this.api.cancelOrder(order));
      this.toasts.success(`Cancelled ${order.side.toLowerCase()} ${order.quantity} ${order.symbol}.`);
      this.reload();
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        this.stale.set(true);
      } else {
        this.toasts.error(describe(error));
      }
    } finally {
      this.cancelling.set(null);
    }
  }

  protected message(error: unknown): string {
    return describe(error);
  }

  /**
   * Fetches the portfolio and orders behind the page. Unlike `reload()`, a failure changes nothing
   * on screen (an open ticket keeps its input); the next tick or reconnect tries again.
   */
  private refreshQuietly(): Observable<unknown> {
    const portfolioId = this.portfolioId();
    const reloads = this.reloads;
    const requestedAt = Date.now();
    return forkJoin([this.api.get(portfolioId), this.api.orders(portfolioId)]).pipe(
      tap(([portfolio, orders]) => {
        if (portfolioId !== this.portfolioId() || reloads !== this.reloads) {
          return;
        }

        this.announceFills(this.orders.hasValue() ? this.orders.value() : [], orders);
        this.portfolioRequestedAt.set(requestedAt);
        this.portfolio.set(portfolio);
        this.orders.set(orders);
        this.stale.set(false);
      }),
      catchError(() => EMPTY),
    );
  }

  private announceFills(before: readonly OrderView[], after: readonly OrderView[]): void {
    const open = new Set(before.filter((order) => order.isOpen).map((order) => order.id));
    for (const order of after) {
      if (open.has(order.id) && order.status === 'Filled') {
        this.toasts.success(`${order.side} ${order.quantity} ${order.symbol} filled.`);
      }
    }
  }

  /** Records when the request behind a value was sent, once the value is here. */
  private timed<T>(source: Observable<T>, requestedAt: WritableSignal<number>): Observable<T> {
    return defer(() => {
      const sentAt = Date.now();
      return source.pipe(tap(() => requestedAt.set(sentAt)));
    });
  }
}
