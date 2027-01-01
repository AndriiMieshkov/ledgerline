import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { Formats } from '../../../core/i18n/formats';
import { I18n } from '../../../core/i18n/i18n';
import { AllocationPart } from '../portfolio-value';

/**
 * Presentational: one bar split into holdings and cash. The list below names every part with its
 * share and value, so it is the legend and the text alternative, and colour never stands alone.
 */
@Component({
  selector: 'app-allocation-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 id="allocation-title">{{ t().value.allocation }}</h2>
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
            <span class="name">{{ part.name }}</span>
            <span class="value">{{ format.money(part.value, currency(), 0) }}</span>
            <strong>{{ format.percent(part.share, 1) }}</strong>
          </li>
        }
      </ul>
    } @else {
      <p class="hint">{{ t().value.allocationEmpty }}</p>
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
    /* High contrast would paint every part the same. */
    .bar span,
    .swatch {
      forced-color-adjust: none;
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
  protected readonly t = inject(I18n).t;
  protected readonly format = inject(Formats);

  readonly parts = input.required<readonly AllocationPart[]>();
  readonly currency = input.required<string>();

  protected readonly active = signal<string | null>(null);
  protected readonly drawn = computed(() =>
    this.parts().map((part) => ({
      ...part,
      name: part.slot === null ? this.t().value.cash : part.label === 'Other' ? this.t().value.other : part.label,
      colour: part.slot === null ? 'var(--chart-cash)' : `var(--chart-${part.slot + 1})`,
    })),
  );
}
