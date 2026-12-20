import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { OrderStatus, OrderView } from '../portfolios/portfolio.adapter';

const STATUS_LABELS: Record<OrderStatus, string> = {
  New: 'New',
  Accepted: 'Open',
  Filled: 'Filled',
  Cancelled: 'Cancelled',
  Rejected: 'Rejected',
};

/** Presentational: newest orders first, with a cancel action on open orders when allowed. */
@Component({
  selector: 'app-order-history',
  imports: [CurrencyPipe, DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (orders().length) {
      <ol class="orders" aria-label="Order history">
        @for (order of orders(); track order.id) {
          <li [attr.data-order-id]="order.id">
            <span class="chip" [attr.data-status]="order.status">{{ label(order.status) }}</span>
            <span class="what">
              <strong>{{ order.side }} {{ order.quantity }} {{ order.symbol }}</strong>
              <small>
                {{ order.type }}
                @if (order.limitPrice !== null) {
                  · limit {{ order.limitPrice | currency: currency() }}
                }
                @if (order.fillPrice !== null) {
                  · filled at {{ order.fillPrice | currency: currency() }}
                }
              </small>
            </span>
            <time [attr.datetime]="order.createdAt">{{ order.createdAt | date: 'short' }}</time>
            @if (canCancel() && order.isOpen) {
              <button
                type="button"
                [disabled]="cancelling() === order.id"
                (click)="cancelOrder.emit(order)"
                [attr.aria-label]="'Cancel ' + order.side + ' ' + order.quantity + ' ' + order.symbol"
              >
                {{ cancelling() === order.id ? 'Cancelling…' : 'Cancel' }}
              </button>
            }
          </li>
        }
      </ol>
    } @else {
      <p class="none">No orders yet.</p>
    }
  `,
  styles: `
    .orders { list-style: none; margin: 0; padding: 0; border: 1px solid var(--border); border-radius: 0.75rem; background: var(--surface); }
    li { display: grid; grid-template-columns: 6rem 1fr auto auto; gap: 0.75rem; align-items: center; padding: 0.6rem 1rem; border-bottom: 1px solid var(--border); }
    li:last-child { border-bottom: 0; }
    .what { display: grid; }
    small, time { color: var(--muted); font-size: 0.85rem; }
    .chip { justify-self: start; padding: 0.1rem 0.6rem; border-radius: 999px; font-size: 0.8rem; font-weight: 600; border: 1px solid currentColor; }
    .chip[data-status='Filled'] { color: var(--success); }
    .chip[data-status='Accepted'], .chip[data-status='New'] { color: var(--accent); }
    .chip[data-status='Cancelled'] { color: var(--muted); }
    .chip[data-status='Rejected'] { color: var(--danger); }
    .none { color: var(--muted); }
  `,
})
export class OrderHistory {
  readonly orders = input.required<readonly OrderView[]>();
  readonly currency = input.required<string>();
  readonly canCancel = input(false);
  /** Id of the order whose cancel request is in flight. */
  readonly cancelling = input<string | null>(null);

  readonly cancelOrder = output<OrderView>();

  protected label(status: OrderStatus): string {
    return STATUS_LABELS[status];
  }
}
