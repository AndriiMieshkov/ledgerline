import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { firstValueFrom, of } from 'rxjs';
import { SessionStore } from '../../core/auth/session.store';
import { describe } from '../../core/errors/global-error-handler';
import { ApiError } from '../../core/http/api-error';
import { ToastService } from '../../core/ui/toast.service';
import { EmptyState } from '../../shared/ui/empty-state';
import { LoadingState } from '../../shared/ui/loading-state';
import { OrderView } from '../portfolios/portfolio.adapter';
import { PortfolioApi } from '../portfolios/portfolio.api';
import { PositionsTable } from '../portfolios/positions-table';
import { OrderHistory } from './order-history';
import { OrderTicket } from './order-ticket';

/**
 * Smart component for one portfolio: loads the portfolio, its orders and (for traders) the
 * instruments, and reloads them after every change. The ticket only exists for traders; the API
 * enforces the same rule.
 */
@Component({
  selector: 'app-portfolio-detail-page',
  imports: [CurrencyPipe, RouterLink, EmptyState, LoadingState, OrderHistory, OrderTicket, PositionsTable],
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

  protected readonly canTrade = computed(() => this.session.roles().includes('trader'));
  protected readonly ticketOpen = signal(false);
  protected readonly stale = signal(false);
  protected readonly cancelling = signal<string | null>(null);

  protected readonly portfolio = rxResource({
    params: () => this.portfolioId(),
    stream: ({ params }) => this.api.get(params),
  });

  protected readonly orders = rxResource({
    params: () => this.portfolioId(),
    stream: ({ params }) => this.api.orders(params),
  });

  protected readonly instruments = rxResource({
    params: () => this.canTrade(),
    stream: ({ params }) => (params ? this.api.instruments() : of([])),
  });

  protected reload(): void {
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
}
