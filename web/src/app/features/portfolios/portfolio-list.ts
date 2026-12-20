import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PortfolioSummary } from './portfolio.adapter';

/** Presentational: renders what it is given, knows nothing about HTTP or the store. */
@Component({
  selector: 'app-portfolio-list',
  imports: [CurrencyPipe, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <ul class="portfolios">
      @for (portfolio of portfolios(); track portfolio.id) {
        <li>
          <h2><a [routerLink]="['/portfolios', portfolio.id]">{{ portfolio.name }}</a></h2>
          <dl>
            <div><dt>Cash</dt><dd>{{ portfolio.cash | currency: portfolio.currency }}</dd></div>
            <div><dt>Available</dt><dd>{{ portfolio.availableCash | currency: portfolio.currency }}</dd></div>
            <div><dt>Reserved</dt><dd>{{ portfolio.reservedCash | currency: portfolio.currency }}</dd></div>
            <div><dt>Positions</dt><dd>{{ portfolio.positionCount }}</dd></div>
          </dl>
        </li>
      }
    </ul>
  `,
  styles: `
    .portfolios { list-style: none; margin: 0; padding: 0; display: grid; gap: 1rem; grid-template-columns: repeat(auto-fill, minmax(16rem, 1fr)); }
    li { padding: 1.25rem; border: 1px solid var(--border); border-radius: 0.75rem; background: var(--surface); }
    h2 { margin: 0 0 1rem; font-size: 1.05rem; }
    dl { margin: 0; display: grid; gap: 0.4rem; }
    dl div { display: flex; justify-content: space-between; }
    dt { color: var(--muted); }
    dd { margin: 0; font-variant-numeric: tabular-nums; }
  `,
})
export class PortfolioList {
  readonly portfolios = input.required<readonly PortfolioSummary[]>();
}
