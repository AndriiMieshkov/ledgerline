import { CurrencyPipe, DatePipe, PercentPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { ValueRange } from '../../core/api/generated/models';
import { RangeChange } from './live-value-history';

const PAST: Readonly<Record<ValueRange, string>> = { Hour: 'past hour', Day: 'past day', Week: 'past week' };

/** Presentational: a gain or loss in words, with an arrow and a colour that only repeat them. */
@Component({
  selector: 'app-value-change',
  imports: [CurrencyPipe, DatePipe, PercentPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let c = change();
    <p data-testid="value-change" [class.gain]="c.amount > 0" [class.loss]="c.amount < 0">
      @if (c.amount !== 0) {
        <span class="arrow" aria-hidden="true">{{ c.amount > 0 ? '▲' : '▼' }}</span>
        <span class="visually-hidden">{{ c.amount > 0 ? 'Up' : 'Down' }}</span>
      }
      {{ abs(c.amount) | currency: currency() }}
      ({{ abs(c.ratio) | percent: '1.2-2' }})
      <span class="period">
        @if (c.isWholeRange) {
          {{ past[c.range] }}
        } @else {
          since {{ c.since | date: 'd MMM, HH:mm' }}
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

  protected readonly past = PAST;
  protected readonly abs = Math.abs;
}
