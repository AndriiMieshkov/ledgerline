import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { describe } from '../../core/errors/global-error-handler';
import { EmptyState } from '../../shared/ui/empty-state';
import { LoadingState } from '../../shared/ui/loading-state';
import { PortfolioApi } from './portfolio.api';
import { PortfolioList } from './portfolio-list';

/** Smart component: loads data and chooses the state to show; the list only renders. */
@Component({
  selector: 'app-portfolios-page',
  imports: [EmptyState, LoadingState, PortfolioList],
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
      <app-portfolio-list [portfolios]="portfolios.value()!" />
    } @else {
      <app-empty-state title="No portfolios yet" message="Portfolios you own will appear here." />
    }
  `,
})
export class PortfoliosPage {
  private readonly api = inject(PortfolioApi);

  protected readonly portfolios = rxResource({ stream: () => this.api.list() });

  protected message(error: unknown): string {
    return describe(error);
  }
}
