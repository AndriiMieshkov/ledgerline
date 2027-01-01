import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Formats } from '../../core/i18n/formats';
import { I18n } from '../../core/i18n/i18n';
import { PriceStore } from '../../core/market/price.store';
import { withLivePrices } from './live-prices';
import { PortfolioTrend } from './portfolio-trend';
import { totalValue } from './portfolio-value';
import { PortfolioDetail } from './portfolio.adapter';
import { totalPositions, valuePosition } from './positions';

/** One portfolio at live prices. Its history loads when the card scrolls into view, not for a whole list at once. */
@Component({
  selector: 'app-portfolio-card',
  imports: [PortfolioTrend, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let p = portfolio();
    <article class="panel">
      <h2>
        <a [routerLink]="['/portfolios', p.id]">{{ p.name }}</a>
      </h2>
      <p class="total">
        <span class="visually-hidden">{{ t().portfolios.totalValue }} </span>{{ format.money(total(), p.currency) }}
      </p>
      @defer (on viewport) {
        <app-portfolio-trend [portfolioId]="p.id" [currency]="p.currency" [total]="total()" [pricedAt]="pricedAt()" />
      } @placeholder {
        <div class="trend-space"></div>
      }
      <dl>
        <div>
          <dt>{{ t().common.availableCash }}</dt>
          <dd>{{ format.money(p.availableCash, p.currency) }}</dd>
        </div>
        <div>
          <dt>{{ t().common.unrealisedPnl }}</dt>
          <dd [class.gain]="pnl() > 0" [class.loss]="pnl() < 0">{{ format.money(pnl(), p.currency) }}</dd>
        </div>
        <div>
          <dt>{{ t().portfolios.holdings }}</dt>
          <dd>{{ holdings() }}</dd>
        </div>
      </dl>
    </article>
  `,
  styles: `
    :host {
      display: block;
      container-type: inline-size;
    }
    article {
      --trend-height: 5rem;
      --trend-margin: var(--space-4) 0;
      position: relative;
      display: grid;
      /* The change keeps its line while the history loads, so nothing below moves. */
      grid-template:
        'name'
        'total'
        'change' minmax(1lh, auto)
        'trend'
        'facts' / minmax(0, 1fr);
      padding: var(--space-5);
      transition: border-color 120ms;
    }
    article:hover {
      border-color: var(--accent);
    }
    h2 {
      grid-area: name;
      margin: 0;
    }
    a {
      color: inherit;
      text-decoration: none;
    }
    /* The whole card is the link; screen readers still hear only its name. */
    a::after {
      content: '';
      position: absolute;
      inset: 0;
      border-radius: var(--radius-md);
    }
    a:focus-visible {
      outline: none;
    }
    a:focus-visible::after {
      outline: 2px solid var(--accent);
      outline-offset: 2px;
    }
    .total {
      grid-area: total;
      margin: 0;
      font-size: 2rem;
      font-weight: 600;
      line-height: 1.3;
      letter-spacing: -0.02em;
      font-variant-numeric: tabular-nums;
    }
    .trend-space {
      grid-area: trend;
      height: var(--trend-height);
      margin: var(--trend-margin);
    }
    dl {
      grid-area: facts;
      display: grid;
      gap: var(--space-2);
      margin: 0;
    }
    dl div {
      display: flex;
      align-items: baseline;
      justify-content: space-between;
      gap: var(--space-4);
    }
    dt {
      font-size: var(--text-sm);
    }
    dd {
      font-weight: 600;
      text-align: right;
    }
    .gain {
      color: var(--success);
    }
    .loss {
      color: var(--danger);
    }
    @container (width >= 52rem) {
      article {
        --trend-height: 6.5rem;
        --trend-margin: 0;
        grid-template:
          'name trend facts' auto
          'total trend facts' auto
          'change trend facts' minmax(1lh, 1fr) / auto minmax(0, 1fr) 17rem;
        column-gap: var(--space-6);
      }
      dl {
        align-content: center;
        padding-left: var(--space-5);
        border-left: 1px solid var(--border);
      }
    }
  `,
})
export class PortfolioCard {
  protected readonly t = inject(I18n).t;
  protected readonly format = inject(Formats);

  readonly portfolio = input.required<PortfolioDetail>();
  /** When the portfolio was requested, in milliseconds since the epoch. */
  readonly requestedAt = input.required<number>();

  private readonly live = inject(PriceStore);
  private readonly positions = withLivePrices(
    computed(() => this.portfolio().positions),
    this.requestedAt,
    this.live,
    (position, marketPrice) => ({ ...position, marketPrice }),
  );

  protected readonly pricedAt = computed(() => Math.max(this.live.receivedAt() ?? 0, this.requestedAt()));
  protected readonly total = computed(() => totalValue(this.portfolio(), this.positions()));
  protected readonly pnl = computed(() => totalPositions(this.positions().map(valuePosition)).unrealisedPnl);
  protected readonly holdings = computed(() => {
    const symbols = this.portfolio().positions.map((position) => position.symbol);
    return symbols.length > 3
      ? `${symbols.slice(0, 2).join(', ')} +${symbols.length - 2}`
      : symbols.join(', ') || this.t().portfolios.noHoldings;
  });
}
