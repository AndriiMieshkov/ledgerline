import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { Formats } from '../../core/i18n/formats';
import { I18n } from '../../core/i18n/i18n';
import { OrderText } from '../../core/i18n/messages.en';
import { Icon } from '../../shared/ui/icon';
import { OrderFilter, OrderPage, OrderStatus, OrderView } from '../portfolios/portfolio.adapter';
import { groupByDay } from './order-days';
import { orderText } from './order-text';

/** Chip tint per status; the label carries the meaning. */
const STATUS_TONES: Record<OrderStatus, string> = {
  New: 'active',
  Accepted: 'active',
  Filled: 'good',
  Cancelled: '',
  Rejected: 'bad',
};

const FILTERS: readonly OrderFilter[] = ['All', 'Open', 'Filled', 'Cancelled'];

/**
 * Presentational: one page of orders, newest first and grouped by day, with the filter and paging
 * controls and a cancel action on open orders when allowed.
 */
@Component({
  selector: 'app-order-history',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <fieldset class="segmented">
      <legend class="visually-hidden">{{ t().orders.show }}</legend>
      @for (option of filters; track option) {
        <label>
          <input
            type="radio"
            name="order-filter"
            class="visually-hidden"
            [value]="option"
            [checked]="option === filter()"
            (change)="filterChange.emit(option)"
          />
          <span>
            {{ t().orders.filter[option] }}
            @if (option === 'Open' && openCount()) {
              <span class="count">{{ openCount() }}</span>
            }
          </span>
        </label>
      }
    </fieldset>

    @if (page().items.length) {
      <div
        class="panel"
        role="group"
        [attr.aria-label]="t().orders.history"
        [class.stale]="loading()"
        [attr.aria-busy]="loading()"
      >
        @for (day of days(); track day.date) {
          <h3>{{ day.name ? t().orders[day.name] : format.date(day.date, 'weekday') }}</h3>
          <ol class="entries">
            @for (order of day.orders; track order.id) {
              <li [attr.data-order-id]="order.id">
                <span class="chip" [class]="tone(order.status)">{{ t().orders.status[order.status] }}</span>
                <span class="what">
                  <strong>{{ t().orders.order(text(order)) }}</strong>
                  <small>
                    {{ t().orders.type[order.type] }}
                    @if (order.limitPrice !== null) {
                      {{ format.money(order.limitPrice, currency()) }}
                    }
                    @if (order.fillPrice !== null) {
                      · {{ t().orders.filledAt(format.money(order.fillPrice, currency())) }}
                    }
                  </small>
                </span>
                <time [attr.datetime]="order.createdAt">{{ format.date(order.createdAt, 'time') }}</time>
                @if (canCancel() && order.isOpen) {
                  <button
                    type="button"
                    [disabled]="cancelling() === order.id"
                    (click)="cancelOrder.emit(order)"
                    [attr.aria-label]="t().orders.cancelLabel(text(order))"
                  >
                    {{ cancelling() === order.id ? t().orders.cancelling : t().orders.cancel }}
                  </button>
                }
              </li>
            }
          </ol>
        }
      </div>
      @if (page().total > page().pageSize) {
        <nav [attr.aria-label]="t().orders.pages">
          <p class="hint" aria-live="polite">
            {{ t().orders.range(format.number(first()), format.number(last()), format.number(page().total)) }}
          </p>
          <button type="button" [disabled]="page().page === 1" (click)="pageChange.emit(page().page - 1)">
            <app-icon name="chevron-left" />{{ t().orders.newer }}
          </button>
          <button type="button" [disabled]="last() >= page().total" (click)="pageChange.emit(page().page + 1)">
            {{ t().orders.older }}<app-icon name="chevron-right" />
          </button>
        </nav>
      }
    } @else {
      <p class="panel none">{{ t().orders.none[filter()] }}</p>
    }
  `,
  styles: `
    .segmented {
      width: fit-content;
      max-width: 100%;
      margin-bottom: var(--space-3);
    }
    .count {
      margin-left: var(--space-1);
      padding: 0 0.4rem;
      border-radius: 1rem;
      background: var(--accent-soft);
      color: var(--accent);
      font-size: var(--text-xs);
      font-weight: 600;
    }
    .panel {
      overflow: clip;
      transition: opacity 120ms;
    }
    .stale {
      opacity: 0.5;
    }
    h3 {
      margin: 0;
      padding: var(--space-2) var(--space-4);
      border-bottom: 1px solid var(--border);
      background: var(--background);
      color: var(--muted);
      font-size: var(--text-sm);
      font-weight: 600;
    }
    /* Some languages write weekdays in lower case; a heading still starts with a capital. */
    h3::first-letter {
      text-transform: uppercase;
    }
    ol + h3 {
      border-top: 1px solid var(--border);
    }
    nav {
      display: flex;
      align-items: center;
      gap: var(--space-2);
      margin-top: var(--space-3);
    }
    nav p {
      margin-right: auto;
    }
    .none {
      margin: 0;
      padding: var(--space-5);
      color: var(--muted);
      text-align: center;
    }
    @media (width < 40rem) {
      .segmented {
        width: 100%;
      }
      .segmented label > span {
        padding-inline: var(--space-1);
      }
    }
  `,
})
export class OrderHistory {
  protected readonly t = inject(I18n).t;
  protected readonly format = inject(Formats);

  readonly page = input.required<OrderPage>();
  readonly filter = input.required<OrderFilter>();
  /** Open orders in the whole portfolio, whatever the filter shows. */
  readonly openCount = input(0);
  /** Another page is on its way: the old one stays, dimmed, instead of a jump. */
  readonly loading = input(false);
  readonly currency = input.required<string>();
  readonly canCancel = input(false);
  /** Id of the order whose cancel request is in flight. */
  readonly cancelling = input<string | null>(null);

  readonly cancelOrder = output<OrderView>();
  readonly filterChange = output<OrderFilter>();
  readonly pageChange = output<number>();

  protected readonly filters = FILTERS;
  protected readonly days = computed(() => groupByDay(this.page().items, new Date()));
  protected readonly first = computed(() => (this.page().page - 1) * this.page().pageSize + 1);
  protected readonly last = computed(() => this.first() + this.page().items.length - 1);

  protected text(order: OrderView): OrderText {
    return orderText(order, this.format);
  }

  protected tone(status: OrderStatus): string {
    return STATUS_TONES[status];
  }
}
