import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { Formats } from '../../core/i18n/formats';
import { I18n } from '../../core/i18n/i18n';
import { RangeChange } from './live-value-history';

/** Presentational: a gain or loss in words, with an arrow and a colour that only repeat them. */
@Component({
  selector: 'app-value-change',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let c = change();
    <p data-testid="value-change" [class.gain]="c.amount > 0" [class.loss]="c.amount < 0">
      @if (c.amount !== 0) {
        <span class="arrow" aria-hidden="true">{{ c.amount > 0 ? '▲' : '▼' }}</span>
        <span class="visually-hidden">{{ c.amount > 0 ? t().value.up : t().value.down }}</span>
      }
      {{ format.money(abs(c.amount), currency()) }}
      ({{ format.percent(abs(c.ratio), 2) }})
      <span class="period">
        @if (c.isWholeRange) {
          {{ t().value.past[c.range] }}
        } @else {
          {{ t().value.since(format.date(c.since, 'dayTime')) }}
        }
      </span>
    </p>
  `,
  styles: `
    p {
      margin: 0;
      font-weight: 600;
      font-variant-numeric: tabular-nums;
    }
    .arrow {
      font-size: 0.75rem;
    }
    .gain {
      color: var(--success);
    }
    .loss {
      color: var(--danger);
    }
    .period {
      margin-left: var(--space-1);
      color: var(--muted);
      font-weight: 400;
    }
  `,
})
export class ValueChangeLine {
  readonly change = input.required<RangeChange>();
  readonly currency = input.required<string>();

  protected readonly t = inject(I18n).t;
  protected readonly format = inject(Formats);
  protected readonly abs = Math.abs;
}
