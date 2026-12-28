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

/** Chip tint per status; the label carries the meaning. */
const STATUS_TONES: Record<OrderStatus, string> = {
  New: 'active',
  Accepted: 'active',
  Filled: 'good',
  Cancelled: '',
  Rejected: 'bad',
};

/** Presentational: newest orders first, with a cancel action on open orders when allowed. */
@Component({
  selector: 'app-order-history',
  imports: [CurrencyPipe, DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (orders().length) {
      <ol class="panel entries" aria-label="Order history">
        @for (order of orders(); track order.id) {
          <li [attr.data-order-id]="order.id">
            <span class="chip" [class]="tone(order.status)">{{ label(order.status) }}</span>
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
      <p class="hint">No orders yet.</p>
    }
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

  protected tone(status: OrderStatus): string {
    return STATUS_TONES[status];
  }
}
