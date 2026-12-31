import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { describe } from '../../core/errors/global-error-handler';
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
    <h1>Portfolios</h1>
    @if (portfolios.isLoading()) {
      <app-loading-state label="Loading portfolios…" />
    } @else if (portfolios.error(); as error) {
      <app-empty-state title="Portfolios could not be loaded" [message]="message(error)" tone="problem">
        <button type="button" (click)="portfolios.reload()">Try again</button>
      </app-empty-state>
    } @else if (portfolios.value()?.length) {
      <app-portfolio-list [portfolios]="portfolios.value()!" [requestedAt]="requestedAt()" />
    } @else {
      <app-empty-state title="No portfolios yet" message="Portfolios you own will appear here." />
    }
    <app-market-prices />
  `,
})
export class PortfoliosPage {
  private readonly api = inject(PortfolioApi);

  protected readonly requestedAt = signal(0);
  protected readonly portfolios = rxResource({ stream: () => timed(this.api.list(), this.requestedAt) });

  protected message(error: unknown): string {
    return describe(error);
  }
}
