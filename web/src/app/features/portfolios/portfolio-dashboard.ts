import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { ValueRange } from '../../core/api/generated/models';
import { Formats } from '../../core/i18n/formats';
import { I18n } from '../../core/i18n/i18n';
import { AllocationChart } from './charts/allocation-chart';
import { ValueChart } from './charts/value-chart';
import { liveValueHistory } from './live-value-history';
import { allocate, totalValue } from './portfolio-value';
import { PortfolioDetail, PositionView } from './portfolio.adapter';
import { ValueChangeLine } from './value-change';

/**
 * What a portfolio is worth: the total, its change over the chosen range, the value chart and the
 * allocation. Loads the stored history once per range; streamed prices then move all four and
 * continue the line without requests.
 */
@Component({
  selector: 'app-portfolio-dashboard',
  imports: [AllocationChart, ValueChangeLine, ValueChart],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="total">
      <p class="label" id="total-label">{{ t().portfolios.totalValue }}</p>
      <p class="amount" data-testid="total-value" aria-labelledby="total-label">
        {{ format.money(total(), portfolio().currency) }}
      </p>
      <div class="change">
        @if (history.change(); as change) {
          <app-value-change [change]="change" [currency]="portfolio().currency" />
        }
      </div>
    </div>

    <div class="charts">
      <app-value-chart
        class="panel"
        [points]="history.points()"
        [range]="range()"
        [currency]="portfolio().currency"
        [loading]="history.status() === 'loading'"
        [failed]="history.status() === 'error'"
        (rangeChange)="range.set($event)"
      />
      <app-allocation-chart class="panel" [parts]="parts()" [currency]="portfolio().currency" />
    </div>
  `,
  styles: `
    :host {
      display: block;
      margin-bottom: var(--space-5);
    }
    p {
      margin: 0;
    }
    .label {
      color: var(--muted);
      font-size: var(--text-sm);
    }
    .amount {
      font-size: var(--text-hero);
      font-weight: 600;
      line-height: 1.1;
      letter-spacing: -0.03em;
      /* The figure changes every two seconds; equal digits keep it from shaking. */
      font-variant-numeric: tabular-nums;
    }
    /* Keeps its line while the history loads, so nothing below moves. */
    .change {
      min-height: 1lh;
      margin: var(--space-2) 0 var(--space-5);
    }
    .charts {
      display: grid;
      grid-template-columns: minmax(0, 1fr);
      gap: var(--space-4);
    }
    @container portfolio (width >= 56rem) {
      .charts {
        grid-template-columns: minmax(0, 1fr) 21rem;
      }
    }
  `,
})
export class PortfolioDashboard {
  protected readonly t = inject(I18n).t;
  protected readonly format = inject(Formats);

  readonly portfolio = input.required<PortfolioDetail>();
  /** The portfolio's positions at live prices. */
  readonly positions = input.required<readonly PositionView[]>();
  /** When those prices were current, in milliseconds since the epoch. */
  readonly pricedAt = input.required<number>();

  protected readonly range = signal<ValueRange>('Day');
  protected readonly total = computed(() => totalValue(this.portfolio(), this.positions()));
  protected readonly parts = computed(() => allocate(this.portfolio().cash, this.positions()));
  protected readonly history = liveValueHistory({
    portfolioId: computed(() => this.portfolio().id),
    range: this.range,
    total: this.total,
    pricedAt: this.pricedAt,
  });
}
