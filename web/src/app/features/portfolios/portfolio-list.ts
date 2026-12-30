import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { PortfolioCard } from './portfolio-card';
import { PortfolioDetail } from './portfolio.adapter';

/** Presentational: one card per portfolio. */
@Component({
  selector: 'app-portfolio-list',
  imports: [PortfolioCard],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <ul>
      @for (portfolio of portfolios(); track portfolio.id) {
        <li><app-portfolio-card [portfolio]="portfolio" [requestedAt]="requestedAt()" /></li>
      }
    </ul>
  `,
  styles: `
    ul {
      display: grid;
      gap: var(--space-4);
      list-style: none;
      margin: 0;
      padding: 0;
    }
  `,
})
export class PortfolioList {
  readonly portfolios = input.required<readonly PortfolioDetail[]>();
  readonly requestedAt = input.required<number>();
}
