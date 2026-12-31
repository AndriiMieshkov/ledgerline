import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { linePath, scaleFor } from './charts/value-series';
import { liveValueHistory } from './live-value-history';
import { ValueChangeLine } from './value-change';

/**
 * The past day of a portfolio on its card: the gain or loss in words and a small line. It has no box
 * of its own, so the card places both parts. The line repeats what the words say, so it is hidden
 * from screen readers; the full chart is one click away.
 */
@Component({
  selector: 'app-portfolio-trend',
  imports: [ValueChangeLine],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (history.change(); as change) {
      <app-value-change [change]="change" [currency]="currency()" />
    }
    <svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
      @if (line(); as d) {
        <path class="area" [attr.d]="d + 'L100 100L0 100Z'" />
        <path class="line" [attr.d]="d" />
      }
    </svg>
  `,
  styles: `
    :host {
      display: contents;
    }
    app-value-change {
      grid-area: change;
    }
    svg {
      grid-area: trend;
      width: 100%;
      height: var(--trend-height);
      margin: var(--trend-margin);
      overflow: visible;
    }
    .line {
      fill: none;
      stroke: var(--accent);
      stroke-width: 2;
      stroke-linejoin: round;
      stroke-linecap: round;
      vector-effect: non-scaling-stroke;
    }
    .area {
      fill: var(--accent);
      opacity: 0.08;
    }
  `,
})
export class PortfolioTrend {
  readonly portfolioId = input.required<string>();
  readonly currency = input.required<string>();
  readonly total = input.required<number>();
  readonly pricedAt = input.required<number>();

  protected readonly history = liveValueHistory({
    portfolioId: this.portfolioId,
    range: signal('Day'),
    total: this.total,
    pricedAt: this.pricedAt,
  });

  protected readonly line = computed(() => {
    const points = this.history.points();
    return points.length > 1 ? linePath(points, scaleFor(points)) : null;
  });
}
