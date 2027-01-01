import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  ElementRef,
  inject,
  Injector,
  input,
  linkedSignal,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, EMPTY, exhaustMap, firstValueFrom, forkJoin, Observable, of, Subject, switchMap, tap } from 'rxjs';
import { SessionStore } from '../../core/auth/session.store';
import { describe } from '../../core/errors/describe';
import { Formats } from '../../core/i18n/formats';
import { I18n } from '../../core/i18n/i18n';
import { ApiError } from '../../core/http/api-error';
import { PriceStore } from '../../core/market/price.store';
import { onReconnect, TickWatch } from '../../core/market/tick-watch';
import { ToastService } from '../../core/ui/toast.service';
import { Icon } from '../../shared/ui/icon';
import { EmptyState } from '../../shared/ui/empty-state';
import { LoadingState } from '../../shared/ui/loading-state';
import { withLivePrices } from '../portfolios/live-prices';
import { OrderFilter, OrderPage, OrderView } from '../portfolios/portfolio.adapter';
import { PortfolioApi } from '../portfolios/portfolio.api';
import { PortfolioDashboard } from '../portfolios/portfolio-dashboard';
import { PositionsTable } from '../portfolios/positions-table';
import { totalPositions, valuePosition } from '../portfolios/positions';
import { timed } from '../portfolios/timed';
import { dueOrders } from './marketable';
import { OrderHistory } from './order-history';
import { orderText } from './order-text';
import { OrderTicket } from './order-ticket';

interface OrderQuery {
  readonly portfolioId: string;
  readonly filter: OrderFilter;
  readonly page: number;
}

/**
 * Smart component for one portfolio: loads the portfolio, a page of its orders and (for traders) the
 * instruments, and reloads them after every change. Streamed prices update the page in place; the
 * portfolio and orders are fetched again only when a tick filled an order. The ticket only exists for traders; the API
 * enforces the same rule.
 */
@Component({
  selector: 'app-portfolio-detail-page',
  imports: [RouterLink, EmptyState, Icon, LoadingState, OrderHistory, OrderTicket, PortfolioDashboard, PositionsTable],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './portfolio-detail.page.html',
  styleUrl: './portfolio-detail.page.scss',
})
export class PortfolioDetailPage {
  /** From the route (component input binding). */
  readonly portfolioId = input.required<string>();

  protected readonly t = inject(I18n).t;
  protected readonly format = inject(Formats);
  private readonly api = inject(PortfolioApi);
  private readonly session = inject(SessionStore);
  private readonly toasts = inject(ToastService);
  private readonly live = inject(PriceStore);
  private readonly injector = inject(Injector);
  private readonly newOrder = viewChild<ElementRef<HTMLElement>>('newOrder');
  private readonly ordersTitle = viewChild<ElementRef<HTMLElement>>('ordersTitle');

  protected readonly canTrade = computed(() => this.session.roles().includes('trader'));
  protected readonly ticketOpen = signal(false);
  protected readonly stale = signal(false);
  protected readonly cancelling = signal<string | null>(null);

  private readonly portfolioRequestedAt = signal(0);
  private readonly instrumentsRequestedAt = signal(0);

  protected readonly portfolio = rxResource({
    params: () => this.portfolioId(),
    stream: ({ params }) => timed(this.api.get(params), this.portfolioRequestedAt),
  });

  /** Which orders the history shows; another portfolio starts over. */
  protected readonly orderQuery = linkedSignal<OrderQuery>(() => ({
    portfolioId: this.portfolioId(),
    filter: 'All',
    page: 1,
  }));

  protected readonly orders = rxResource({
    params: () => this.orderQuery(),
    stream: ({ params }) => this.api.orders(params.portfolioId, params.filter, params.page),
  });

  /** The page on screen: while the next one loads, the previous one stays. */
  protected readonly shownOrders = linkedSignal<
    { portfolioId: string; page: OrderPage | null },
    { portfolioId: string; page: OrderPage | null }
  >({
    source: () => ({
      portfolioId: this.portfolioId(),
      page: this.orders.hasValue() ? this.orders.value() : null,
    }),
    computation: ({ portfolioId, page }, previous) => ({
      portfolioId,
      page: page ?? (previous?.value.portfolioId === portfolioId ? previous.value.page : null),
    }),
  });

  /** Separate from the history, because a tick can fill an order that is not on screen. */
  protected readonly openOrders = rxResource({
    params: () => this.portfolioId(),
    stream: ({ params }) => this.api.openOrders(params),
  });

  protected readonly openCount = computed(() => (this.openOrders.hasValue() ? this.openOrders.value().total : 0));

  protected readonly instruments = rxResource({
    params: () => this.canTrade(),
    stream: ({ params }) => (params ? timed(this.api.instruments(), this.instrumentsRequestedAt) : of([])),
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
      const orders = this.openOrders.hasValue() ? this.openOrders.value().items : [];
      if (this.fills.shouldAsk(dueOrders(orders, this.live.prices()), this.live.receivedAt())) {
        untracked(() => this.refreshes.next());
      }
    });

    // The last page can empty out, for example when its only open order was cancelled.
    effect(() => {
      const page = this.orders.hasValue() ? this.orders.value() : null;
      if (page && page.items.length === 0 && page.page > 1) {
        untracked(() => this.showPage(Math.max(1, Math.ceil(page.total / page.pageSize))));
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
    this.openOrders.reload();
  }

  protected showFilter(filter: OrderFilter): void {
    this.orderQuery.update((query) => ({ ...query, filter, page: 1 }));
  }

  protected showPage(page: number): void {
    this.orderQuery.update((query) => ({ ...query, page }));
  }

  protected openTicket(): void {
    this.ticketOpen.set(true);
  }

  /** The closed ticket takes the focus with it; the button that opened it is where the user was. */
  protected closeTicket(): void {
    this.ticketOpen.set(false);
    afterNextRender(() => this.newOrder()?.nativeElement.focus(), { injector: this.injector });
  }

  protected onPlaced(): void {
    this.showFilter('All'); // The new order is first there, whatever was on screen.
    this.reload();
  }

  protected async cancel(order: OrderView): Promise<void> {
    this.cancelling.set(order.id);
    try {
      await firstValueFrom(this.api.cancelOrder(order));
      this.toasts.success(this.t().orders.cancelledToast(orderText(order, this.format)));
      this.ordersTitle()?.nativeElement.focus(); // The button that had the focus goes away.
      this.reload();
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        this.stale.set(true);
      } else {
        this.toasts.error(describe(error, this.t()));
      }
    } finally {
      this.cancelling.set(null);
    }
  }

  protected message(error: unknown): string {
    return describe(error, this.t());
  }

  /**
   * Fetches the portfolio and orders behind the page. Unlike `reload()`, a failure changes nothing
   * on screen (an open ticket keeps its input); the next tick or reconnect tries again.
   */
  private refreshQuietly(): Observable<unknown> {
    const portfolioId = this.portfolioId();
    const reloads = this.reloads;
    const requestedAt = Date.now();
    const query = this.orderQuery();
    return forkJoin([
      this.api.get(portfolioId),
      this.api.openOrders(portfolioId),
      this.api.orders(portfolioId, query.filter, query.page),
    ]).pipe(
      switchMap(([portfolio, open, orders]) => {
        if (portfolioId !== this.portfolioId() || reloads !== this.reloads) {
          return EMPTY;
        }

        const before = this.openOrders.hasValue() ? this.openOrders.value().items : [];
        this.portfolioRequestedAt.set(requestedAt);
        this.portfolio.set(portfolio);
        this.openOrders.set(open);
        if (query === this.orderQuery()) {
          this.orders.set(orders);
        }

        this.stale.set(false);
        return this.announceFills(before.filter((order) => !open.items.some(({ id }) => id === order.id)));
      }),
      catchError(() => EMPTY),
    );
  }

  /** Orders that stopped being open: filled by a tick, or cancelled in another tab. Only the server knows which. */
  private announceFills(closed: readonly OrderView[]): Observable<unknown> {
    if (closed.length === 0) {
      return EMPTY;
    }

    return forkJoin(closed.map((order) => this.api.order(order.id))).pipe(
      tap((orders) =>
        orders
          .filter((order) => order.status === 'Filled')
          .forEach((order) => this.toasts.success(this.t().orders.filledToast(orderText(order, this.format), null))),
      ),
    );
  }
}
