import { CurrencyPipe, PercentPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { AllocationPart } from '../portfolio-value';

/**
 * Presentational: one bar split into holdings and cash. The list below names every part with its
 * share and value, so it is the legend and the text alternative, and colour never stands alone.
 */
@Component({
  selector: 'app-allocation-chart',
  imports: [CurrencyPipe, PercentPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 id="allocation-title">Allocation</h2>
    @if (parts().length) {
      <div class="bar" aria-hidden="true">
        @for (part of drawn(); track part.label) {
          <span
            [style.flex-grow]="part.share"
            [style.background]="part.colour"
            [class.dim]="active() !== null && active() !== part.label"
            (pointerenter)="active.set(part.label)"
            (pointerleave)="active.set(null)"
          ></span>
        }
      </div>
      <ul aria-labelledby="allocation-title">
        @for (part of drawn(); track part.label) {
          <li
            [class.active]="active() === part.label"
            [attr.data-part]="part.label"
            (pointerenter)="active.set(part.label)"
            (pointerleave)="active.set(null)"
          >
            <span class="swatch" [style.background]="part.colour" aria-hidden="true"></span>
            <span class="name">{{ part.label }}</span>
            <span class="value">{{ part.value | currency: currency() : 'symbol' : '1.0-0' }}</span>
            <strong>{{ part.share | percent: '1.1-1' }}</strong>
          </li>
        }
      </ul>
    } @else {
      <p class="hint">Nothing to show yet: this portfolio is empty.</p>
    }
  `,
  styles: `
    :host {
      display: block;
      padding: var(--space-4) var(--space-5);
    }
    /* As tall as the value chart's header beside it, so both titles share a line. */
    h2 {
      margin-bottom: var(--space-4);
      line-height: 2.25rem;
    }
    .bar {
      display: flex;
      gap: 2px;
      height: 28px;
      margin-bottom: var(--space-4);
    }
    .bar span {
      flex-basis: 0;
      min-width: 2px;
      border-radius: var(--radius-sm);
      transition: opacity 120ms;
    }
    .dim {
      opacity: 0.35;
    }
    ul {
      list-style: none;
      margin: 0 calc(-1 * var(--space-2));
      padding: 0;
    }
    li {
      display: grid;
      grid-template-columns: auto 1fr auto 3.5rem;
      align-items: center;
      gap: var(--space-3);
      padding: 0.3rem var(--space-2);
      border-radius: var(--radius-sm);
      font-variant-numeric: tabular-nums;
    }
    li.active {
      background: var(--background);
    }
    .swatch {
      width: 0.75rem;
      height: 0.75rem;
      border-radius: 3px;
    }
    .value {
      color: var(--muted);
      font-size: var(--text-sm);
    }
    strong {
      font-weight: 600;
      text-align: right;
    }
  `,
})
export class AllocationChart {
  readonly parts = input.required<readonly AllocationPart[]>();
  readonly currency = input.required<string>();

  protected readonly active = signal<string | null>(null);
  protected readonly drawn = computed(() =>
    this.parts().map((part) => ({
      ...part,
      colour: part.slot === null ? 'var(--chart-cash)' : `var(--chart-${part.slot + 1})`,
    })),
  );
}
