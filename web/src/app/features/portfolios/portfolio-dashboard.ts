import { CurrencyPipe, DatePipe, PercentPipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  signal,
  untracked,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ValueRange } from '../../core/api/generated/models';
import { PriceStore } from '../../core/market/price.store';
import { onReconnect } from '../../core/market/tick-watch';
import { AllocationChart } from './charts/allocation-chart';
import { ValueChart } from './charts/value-chart';
import { changeOver, extend, RANGE_LENGTH, ValueHistory, withCurrent } from './charts/value-series';
import { allocate, totalValue } from './portfolio-value';
import { PortfolioDetail, PositionView } from './portfolio.adapter';
import { PortfolioApi } from './portfolio.api';

const PAST: Readonly<Record<ValueRange, string>> = { Hour: 'past hour', Day: 'past day', Week: 'past week' };

interface Loaded {
  readonly portfolioId: string;
  readonly history: ValueHistory | null;
}

/**
 * What a portfolio is worth: the total, its change over the chosen range, the value chart and the
 * allocation. Loads the stored history once per range; streamed prices then move all four and
 * continue the line without requests.
 */
@Component({
  selector: 'app-portfolio-dashboard',
  imports: [AllocationChart, CurrencyPipe, DatePipe, PercentPipe, ValueChart],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="total">
      <p class="label" id="total-label">Total value</p>
      <p class="amount" data-testid="total-value" aria-labelledby="total-label">
        {{ total() | currency: portfolio().currency }}
      </p>
      @if (change(); as c) {
        <p class="change" data-testid="value-change" [class.gain]="c.amount > 0" [class.loss]="c.amount < 0">
          @if (c.amount !== 0) {
            <span aria-hidden="true">{{ c.amount > 0 ? '▲' : '▼' }}</span>
            <span class="visually-hidden">{{ c.amount > 0 ? 'Up' : 'Down' }}</span>
          }
          {{ abs(c.amount) | currency: portfolio().currency }}
          ({{ abs(c.ratio) | percent: '1.2-2' }})
          <span class="period">
            @if (c.isWholeRange) {
              {{ past[c.range] }}
            } @else {
              since {{ c.since | date: 'd MMM, HH:mm' }}
            }
          </span>
        </p>
      }
    </div>

    <div class="charts">
      <app-value-chart
        class="panel"
        [points]="points()"
        [range]="range()"
        [currency]="portfolio().currency"
        [loading]="loaded.status() === 'loading'"
        [failed]="loaded.status() === 'error'"
        (rangeChange)="range.set($event)"
      />
      <app-allocation-chart class="panel" [parts]="parts()" [currency]="portfolio().currency" />
    </div>
  `,
  styles: `
    :host {
      display: block;
      margin-bottom: var(--space-5);
    }
    p {
      margin: 0;
    }
    .label {
      color: var(--muted);
      font-size: var(--text-sm);
    }
    .amount {
      font-size: var(--text-hero);
      font-weight: 600;
      line-height: 1.1;
      letter-spacing: -0.03em;
      /* The figure changes every two seconds; equal digits keep it from shaking. */
      font-variant-numeric: tabular-nums;
    }
    .change {
      margin: var(--space-2) 0 var(--space-5);
      font-weight: 600;
      font-variant-numeric: tabular-nums;
    }
    .change > span:first-child {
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
    .charts {
      display: grid;
      grid-template-columns: minmax(0, 1fr);
      gap: var(--space-4);
    }
    @container portfolio (width >= 56rem) {
      .charts {
        grid-template-columns: minmax(0, 1fr) 21rem;
      }
    }
  `,
})
export class PortfolioDashboard {
  readonly portfolio = input.required<PortfolioDetail>();
  /** The portfolio's positions at live prices. */
  readonly positions = input.required<readonly PositionView[]>();
  /** When those prices were current, in milliseconds since the epoch. */
  readonly pricedAt = input.required<number>();

  private readonly api = inject(PortfolioApi);
  private readonly portfolioId = computed(() => this.portfolio().id);

  protected readonly past = PAST;
  protected readonly abs = Math.abs;
  protected readonly range = signal<ValueRange>('Day');

  protected readonly loaded = rxResource({
    params: () => ({ portfolioId: this.portfolioId(), range: this.range() }),
    stream: ({ params }) => this.api.valueHistory(params.portfolioId, params.range),
  });

  /** The loaded history, continued by ticks. While another range loads, the previous one stays. */
  private readonly series = linkedSignal<Loaded & { status: string }, Loaded>({
    source: () => ({
      portfolioId: this.portfolioId(),
      history: this.loaded.hasValue() ? this.loaded.value() : null,
      status: this.loaded.status(),
    }),
    computation: ({ portfolioId, history, status }, previous) => {
      const keep = status === 'loading' && previous?.value.portfolioId === portfolioId;
      return { portfolioId, history: history ?? (keep ? previous.value.history : null) };
    },
  });

  protected readonly total = computed(() => totalValue(this.portfolio(), this.positions()));
  protected readonly parts = computed(() => allocate(this.portfolio().cash, this.positions()));
  protected readonly points = computed(() => {
    const history = this.series().history;
    return history ? withCurrent(history.points, { at: this.pricedAt(), value: this.total() }) : [];
  });

  protected readonly change = computed(() => {
    const change = changeOver(this.points());
    const history = this.series().history;
    if (!change || !history) {
      return null;
    }

    const missing = change.since - (this.pricedAt() - RANGE_LENGTH[history.range]);
    return { ...change, range: history.range, isWholeRange: missing <= 2 * history.stepMs };
  });

  constructor() {
    effect(() => {
      const point = { at: this.pricedAt(), value: this.total() };
      untracked(() =>
        this.series.update((loaded) =>
          loaded.history ? { ...loaded, history: extend(loaded.history, point) } : loaded,
        ),
      );
    });

    // The line has a hole where the stream was down; the server kept recording.
    onReconnect(inject(PriceStore).status, () => this.loaded.reload());
  }
}
