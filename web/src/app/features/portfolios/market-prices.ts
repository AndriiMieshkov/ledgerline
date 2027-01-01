import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { I18n } from '../../core/i18n/i18n';
import { PriceStore } from '../../core/market/price.store';
import { LivePrice } from './live-price';
import { withLivePrices } from './live-prices';
import { PortfolioApi } from './portfolio.api';
import { timed } from './timed';

/** Every instrument with its live price. */
@Component({
  selector: 'app-market-prices',
  imports: [LivePrice],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 id="market-title">{{ t().portfolios.market }}</h2>
    @if (instruments.error()) {
      <p class="hint">
        {{ t().portfolios.marketFailed }}
        <button type="button" class="link" (click)="instruments.reload()">{{ t().common.tryAgain }}</button>
      </p>
    } @else if (instruments.hasValue()) {
      <ul class="panel" aria-labelledby="market-title">
        @for (item of prices(); track item.symbol) {
          <li [attr.data-symbol]="item.symbol">
            <span class="what">
              <strong>{{ item.symbol }}</strong>
              <small>{{ item.name }}</small>
            </span>
            <app-live-price [symbol]="item.symbol" [price]="item.referencePrice" [currency]="item.currency" />
          </li>
        }
      </ul>
    } @else {
      <p class="hint">{{ t().portfolios.marketLoading }}</p>
    }
  `,
  styles: `
    :host {
      display: block;
      margin-top: var(--space-6);
    }
    :host([hidden]) {
      display: none;
    }
    /* Each cell draws its right and bottom rule; the clipped negative margin hides the outer ones. */
    ul {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(min(17rem, 100%), 1fr));
      list-style: none;
      margin: 0;
      padding: 0;
      overflow: clip;
    }
    li {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: var(--space-4);
      margin: 0 -1px -1px 0;
      padding: var(--space-3) var(--space-4);
      border: solid var(--border);
      border-width: 0 1px 1px 0;
    }
    .what {
      display: grid;
      min-width: 0;
    }
    small {
      overflow: hidden;
      color: var(--muted);
      font-size: var(--text-sm);
      text-overflow: ellipsis;
      white-space: nowrap;
    }
    app-live-price {
      flex: none;
      font-weight: 600;
      font-variant-numeric: tabular-nums;
    }
  `,
})
export class MarketPrices {
  protected readonly t = inject(I18n).t;
  private readonly api = inject(PortfolioApi);
  private readonly requestedAt = signal(0);

  protected readonly instruments = rxResource({ stream: () => timed(this.api.instruments(), this.requestedAt) });
  protected readonly prices = withLivePrices(
    computed(() => (this.instruments.hasValue() ? this.instruments.value() : [])),
    this.requestedAt,
    inject(PriceStore),
    (instrument, referencePrice) => ({ ...instrument, referencePrice }),
  );
}
