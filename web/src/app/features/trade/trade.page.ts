import { ChangeDetectionStrategy, Component, effect, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { describe } from '../../core/errors/describe';
import { I18n } from '../../core/i18n/i18n';
import { EmptyState } from '../../shared/ui/empty-state';
import { LoadingState } from '../../shared/ui/loading-state';
import { PortfolioList } from '../portfolios/portfolio-list';
import { PortfolioApi } from '../portfolios/portfolio.api';
import { timed } from '../portfolios/timed';

/** Trader entry point: opens the only portfolio straight away, or asks which one to trade in. */
@Component({
  selector: 'app-trade-page',
  imports: [EmptyState, LoadingState, PortfolioList],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>{{ t().trade.title }}</h1>
    @if (portfolios.error(); as error) {
      <app-empty-state [title]="t().portfolios.failed" [message]="message(error)" tone="problem">
        <button type="button" (click)="portfolios.reload()">{{ t().common.tryAgain }}</button>
      </app-empty-state>
    } @else if (portfolios.hasValue()) {
      @if (portfolios.value().length) {
        <p>{{ t().trade.choose }}</p>
        <app-portfolio-list [portfolios]="portfolios.value()" [requestedAt]="requestedAt()" />
      } @else {
        <app-empty-state [title]="t().trade.emptyTitle" [message]="t().portfolios.emptyMessage" />
      }
    } @else {
      <app-loading-state [label]="t().portfolios.loading" />
    }
  `,
})
export class TradePage {
  protected readonly t = inject(I18n).t;
  private readonly api = inject(PortfolioApi);
  private readonly router = inject(Router);

  protected readonly requestedAt = signal(0);
  protected readonly portfolios = rxResource({ stream: () => timed(this.api.list(), this.requestedAt) });

  constructor() {
    effect(() => {
      const list = this.portfolios.hasValue() ? this.portfolios.value() : [];
      if (list.length === 1) {
        void this.router.navigate(['/portfolios', list[0].id], { replaceUrl: true });
      }
    });
  }

  protected message(error: unknown): string {
    return describe(error, this.t());
  }
}
