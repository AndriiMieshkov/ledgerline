import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { defer, firstValueFrom, tap } from 'rxjs';
import { AlertView } from '../../core/alerts/alert.model';
import { AlertStore } from '../../core/alerts/alert.store';
import { describe } from '../../core/errors/global-error-handler';
import { ApiError } from '../../core/http/api-error';
import { PriceStore } from '../../core/market/price.store';
import { ToastService } from '../../core/ui/toast.service';
import { EmptyState } from '../../shared/ui/empty-state';
import { LoadingState } from '../../shared/ui/loading-state';
import { withLivePrices } from '../portfolios/live-prices';
import { PortfolioApi } from '../portfolios/portfolio.api';
import { AlertForm } from './alert-form';

/** Smart component: the user's price alerts, kept current by the app-wide store. */
@Component({
  selector: 'app-alerts-page',
  imports: [AlertForm, CurrencyPipe, DatePipe, EmptyState, LoadingState],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Price alerts</h1>

    @if (instruments.error()) {
      <app-empty-state
        title="Instruments could not be loaded"
        message="You need them to create an alert."
        tone="problem"
      >
        <button type="button" (click)="instruments.reload()">Try again</button>
      </app-empty-state>
    } @else {
      <app-alert-form [instruments]="liveInstruments()" />
    }

    <section aria-labelledby="alerts-title">
      <h2 id="alerts-title">Your alerts</h2>
      @if (store.alerts(); as alerts) {
        @if (alerts.length) {
          <ul class="alerts">
            @for (alert of alerts; track alert.id) {
              <li [attr.data-alert-id]="alert.id">
                <span class="chip" [class.triggered]="alert.triggeredAt">{{
                  alert.triggeredAt ? 'Triggered' : 'Active'
                }}</span>
                <span class="what">
                  <strong
                    >{{ alert.symbol }} {{ alert.direction.toLowerCase() }}
                    {{ alert.targetPrice | currency: alert.currency }}</strong
                  >
                  @if (alert.triggeredAt) {
                    <small
                      >Reached {{ alert.triggeredPrice | currency: alert.currency }} ·
                      {{ alert.triggeredAt | date: 'short' }}</small
                    >
                  } @else {
                    <small>Created {{ alert.createdAt | date: 'short' }}</small>
                  }
                </span>
                <button
                  type="button"
                  [disabled]="deleting() === alert.id"
                  (click)="remove(alert)"
                  [attr.aria-label]="deleteLabel(alert)"
                >
                  Delete
                </button>
              </li>
            }
          </ul>
        } @else {
          <app-empty-state title="No alerts yet" message="Create one to be told when a price reaches a level." />
        }
      } @else if (store.failed()) {
        <app-empty-state title="Alerts could not be loaded" tone="problem">
          <button type="button" (click)="store.reload()">Try again</button>
        </app-empty-state>
      } @else {
        <app-loading-state label="Loading alerts…" />
      }
    </section>
  `,
  styles: `
    section {
      margin-top: 1.5rem;
    }
    h2 {
      margin: 0 0 0.75rem;
      font-size: 1.1rem;
    }
    .alerts {
      list-style: none;
      margin: 0;
      padding: 0;
      border: 1px solid var(--border);
      border-radius: 0.75rem;
      background: var(--surface);
    }
    li {
      display: grid;
      grid-template-columns: 6.5rem 1fr auto;
      gap: 0.75rem;
      align-items: center;
      padding: 0.6rem 1rem;
      border-bottom: 1px solid var(--border);
    }
    li:last-child {
      border-bottom: 0;
    }
    .what {
      display: grid;
    }
    @media (width < 40rem) {
      li {
        grid-template-columns: auto 1fr auto;
      }
    }
    small {
      color: var(--muted);
      font-size: 0.85rem;
    }
    .chip {
      justify-self: start;
      padding: 0.1rem 0.6rem;
      border-radius: 999px;
      border: 1px solid currentColor;
      font-size: 0.8rem;
      font-weight: 600;
      color: var(--accent);
    }
    .chip.triggered {
      color: var(--success);
    }
  `,
})
export class AlertsPage {
  protected readonly store = inject(AlertStore);
  private readonly portfolios = inject(PortfolioApi);
  private readonly toasts = inject(ToastService);
  private readonly requestedAt = signal(0);

  protected readonly deleting = signal<string | null>(null);

  protected readonly instruments = rxResource({
    stream: () =>
      defer(() => {
        const sentAt = Date.now();
        return this.portfolios.instruments().pipe(tap(() => this.requestedAt.set(sentAt)));
      }),
  });

  protected readonly liveInstruments = withLivePrices(
    computed(() => (this.instruments.hasValue() ? this.instruments.value() : [])),
    this.requestedAt,
    inject(PriceStore),
    (instrument, referencePrice) => ({ ...instrument, referencePrice }),
  );

  protected deleteLabel(alert: AlertView): string {
    return `Delete alert ${alert.symbol} ${alert.direction.toLowerCase()} ${alert.targetPrice}`;
  }

  protected async remove(alert: AlertView): Promise<void> {
    this.deleting.set(alert.id);
    try {
      await firstValueFrom(this.store.remove(alert.id));
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) {
        this.store.reload(); // Already deleted, for example in another tab.
      } else {
        this.toasts.error(describe(error));
      }
    } finally {
      this.deleting.set(null);
    }
  }
}
