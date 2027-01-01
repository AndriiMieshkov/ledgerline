import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, signal, viewChild } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { defer, firstValueFrom, tap } from 'rxjs';
import { AlertView } from '../../core/alerts/alert.model';
import { AlertStore } from '../../core/alerts/alert.store';
import { describe } from '../../core/errors/describe';
import { Formats } from '../../core/i18n/formats';
import { I18n } from '../../core/i18n/i18n';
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
  imports: [AlertForm, EmptyState, LoadingState],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>{{ t().alerts.title }}</h1>

    @if (instruments.error()) {
      <app-empty-state [title]="t().alerts.instrumentsFailed" [message]="t().alerts.instrumentsNeeded" tone="problem">
        <button type="button" (click)="instruments.reload()">{{ t().common.tryAgain }}</button>
      </app-empty-state>
    } @else {
      <app-alert-form [instruments]="liveInstruments()" />
    }

    <section aria-labelledby="alerts-title">
      <h2 #listTitle id="alerts-title" tabindex="-1">{{ t().alerts.yours }}</h2>
      @if (store.alerts(); as alerts) {
        @if (alerts.length) {
          <ul class="panel entries">
            @for (alert of alerts; track alert.id) {
              <li [attr.data-alert-id]="alert.id">
                <span class="chip" [class]="alert.triggeredAt ? 'good' : 'active'">{{
                  alert.triggeredAt ? t().alerts.triggered : t().alerts.active
                }}</span>
                <span class="what">
                  <strong>{{ condition(alert) }}</strong>
                  @if (alert.triggeredAt) {
                    <small>{{
                      t().alerts.reached(
                        format.money(alert.triggeredPrice, alert.currency),
                        format.date(alert.triggeredAt, 'full')
                      )
                    }}</small>
                  } @else {
                    <small>{{ t().alerts.created(format.date(alert.createdAt, 'full')) }}</small>
                  }
                </span>
                <button
                  type="button"
                  [disabled]="deleting() === alert.id"
                  (click)="remove(alert)"
                  [attr.aria-label]="t().alerts.deleteLabel(condition(alert))"
                >
                  {{ t().alerts.delete }}
                </button>
              </li>
            }
          </ul>
        } @else {
          <app-empty-state [title]="t().alerts.emptyTitle" [message]="t().alerts.emptyMessage" />
        }
      } @else if (store.failed()) {
        <app-empty-state [title]="t().alerts.failed" tone="problem">
          <button type="button" (click)="store.reload()">{{ t().common.tryAgain }}</button>
        </app-empty-state>
      } @else {
        <app-loading-state [label]="t().alerts.loading" />
      }
    </section>
  `,
  styles: `
    section {
      margin-top: var(--space-6);
    }
  `,
})
export class AlertsPage {
  protected readonly t = inject(I18n).t;
  protected readonly format = inject(Formats);
  protected readonly store = inject(AlertStore);
  private readonly portfolios = inject(PortfolioApi);
  private readonly toasts = inject(ToastService);
  private readonly listTitle = viewChild<ElementRef<HTMLElement>>('listTitle');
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

  protected condition({ symbol, direction, targetPrice, currency }: AlertView): string {
    return this.t().alerts.condition(symbol, direction, this.format.money(targetPrice, currency));
  }

  protected async remove(alert: AlertView): Promise<void> {
    this.deleting.set(alert.id);
    try {
      await firstValueFrom(this.store.remove(alert.id));
      this.listTitle()?.nativeElement.focus(); // The button that had the focus goes away.
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) {
        this.store.reload(); // Already deleted, for example in another tab.
      } else {
        this.toasts.error(describe(error, this.t()));
      }
    } finally {
      this.deleting.set(null);
    }
  }
}
