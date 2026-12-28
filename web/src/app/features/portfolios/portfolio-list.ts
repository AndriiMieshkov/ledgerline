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
        <li class="panel">
          <h2>
            <a [routerLink]="['/portfolios', portfolio.id]">{{ portfolio.name }}</a>
          </h2>
          <dl>
            <div>
              <dt>Cash</dt>
              <dd>{{ portfolio.cash | currency: portfolio.currency }}</dd>
            </div>
            <div>
              <dt>Available</dt>
              <dd>{{ portfolio.availableCash | currency: portfolio.currency }}</dd>
            </div>
            <div>
              <dt>Reserved</dt>
              <dd>{{ portfolio.reservedCash | currency: portfolio.currency }}</dd>
            </div>
            <div>
              <dt>Positions</dt>
              <dd>{{ portfolio.positionCount }}</dd>
            </div>
          </dl>
        </li>
      }
    </ul>
  `,
  styles: `
    .portfolios {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--space-4);
      grid-template-columns: repeat(auto-fill, minmax(min(18rem, 100%), 1fr));
    }
    li {
      padding: var(--space-5);
    }
    dl {
      margin: 0;
      display: grid;
      gap: var(--space-1);
    }
    dl div {
      display: flex;
      justify-content: space-between;
    }
  `,
})
export class PortfolioList {
  readonly portfolios = input.required<readonly PortfolioSummary[]>();
}
