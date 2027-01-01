import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { describe } from '../../core/errors/describe';
import { I18n } from '../../core/i18n/i18n';
import { EmptyState } from '../../shared/ui/empty-state';
import { LoadingState } from '../../shared/ui/loading-state';
import { MarketPrices } from './market-prices';
import { PortfolioApi } from './portfolio.api';
import { PortfolioList } from './portfolio-list';
import { timed } from './timed';

/** Smart component: loads data and chooses the state to show; the list only renders. */
@Component({
  selector: 'app-portfolios-page',
  imports: [EmptyState, LoadingState, MarketPrices, PortfolioList],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>{{ t().portfolios.title }}</h1>
    @if (portfolios.isLoading()) {
      <app-loading-state [label]="t().portfolios.loading" />
    } @else if (portfolios.error(); as error) {
      <app-empty-state [title]="t().portfolios.failed" [message]="message(error)" tone="problem">
        <button type="button" (click)="portfolios.reload()">{{ t().common.tryAgain }}</button>
      </app-empty-state>
    } @else if (portfolios.value()?.length) {
      <app-portfolio-list [portfolios]="portfolios.value()!" [requestedAt]="requestedAt()" />
    } @else {
      <app-empty-state [title]="t().portfolios.emptyTitle" [message]="t().portfolios.emptyMessage" />
    }
    <!-- Loads alongside, but appears below the portfolios only once their height is known. -->
    <app-market-prices [hidden]="portfolios.isLoading()" />
  `,
})
export class PortfoliosPage {
  protected readonly t = inject(I18n).t;
  private readonly api = inject(PortfolioApi);

  protected readonly requestedAt = signal(0);
  protected readonly portfolios = rxResource({ stream: () => timed(this.api.list(), this.requestedAt) });

  protected message(error: unknown): string {
    return describe(error, this.t());
  }
}
