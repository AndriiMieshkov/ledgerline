import { ChangeDetectionStrategy, Component, effect, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { describe } from '../../core/errors/global-error-handler';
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
    <h1>Trade</h1>
    @if (portfolios.error(); as error) {
      <app-empty-state title="Portfolios could not be loaded" [message]="message(error)" tone="problem">
        <button type="button" (click)="portfolios.reload()">Try again</button>
      </app-empty-state>
    } @else if (portfolios.hasValue()) {
      @if (portfolios.value().length) {
        <p>Choose a portfolio to trade in.</p>
        <app-portfolio-list [portfolios]="portfolios.value()" [requestedAt]="requestedAt()" />
      } @else {
        <app-empty-state title="No portfolio to trade in" message="Portfolios you own will appear here." />
      }
    } @else {
      <app-loading-state label="Loading portfolios…" />
    }
  `,
})
export class TradePage {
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
    return describe(error);
  }
}
