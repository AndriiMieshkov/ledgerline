import { ScrollingModule } from '@angular/cdk/scrolling';
import { CurrencyPipe, DecimalPipe, PercentPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { LivePrice } from './live-price';
import { PositionView } from './portfolio.adapter';
import {
  filterPositions,
  nextSort,
  PositionSort,
  PositionSortKey,
  sortPositions,
  totalPositions,
  valuePosition,
} from './positions';

const ROW_HEIGHT = 44;
const MAX_VISIBLE_ROWS = 10;

interface Column {
  readonly key: PositionSortKey | null;
  readonly label: string;
}

const COLUMNS: readonly Column[] = [
  { key: 'symbol', label: 'Symbol' },
  { key: 'quantity', label: 'Quantity' },
  { key: null, label: 'Avg cost' },
  { key: null, label: 'Price' },
  { key: 'marketValue', label: 'Value' },
  { key: 'unrealisedPnl', label: 'P&L' },
];

/**
 * Presentational: filter and sort are local signals, every derived value is `computed`, and rows
 * are virtualised so a long list renders only what is on screen.
 */
@Component({
  selector: 'app-positions-table',
  imports: [ScrollingModule, CurrencyPipe, DecimalPipe, LivePrice, PercentPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="toolbar">
      <label for="position-filter">Filter</label>
      <input
        id="position-filter"
        type="search"
        placeholder="Symbol"
        autocomplete="off"
        [value]="filter()"
        (input)="filter.set($any($event.target).value)"
      />
      <span class="count">{{ rows().length }} of {{ valued().length }}</span>
    </div>

    <div class="scroller panel">
      <div class="table" role="table" aria-label="Positions" [attr.aria-rowcount]="rows().length + 1">
        <div class="row head" role="row">
          @for (column of columns; track column.label) {
            <span role="columnheader" [attr.aria-sort]="ariaSort(column.key)">
              @if (column.key; as key) {
                <button type="button" class="sort" (click)="sortBy(key)">
                  {{ column.label }}<span aria-hidden="true">{{ arrow(key) }}</span>
                </button>
              } @else {
                {{ column.label }}
              }
            </span>
          }
        </div>

        @if (rows().length) {
          <cdk-virtual-scroll-viewport [itemSize]="rowHeight" class="body" [style.height.px]="viewportHeight()">
            <div
              class="row"
              role="row"
              *cdkVirtualFor="let row of rows(); trackBy: bySymbol"
              [attr.data-symbol]="row.symbol"
            >
              <span role="cell" class="symbol">{{ row.symbol }}</span>
              <span role="cell">
                {{ row.quantity | number }}
                @if (row.reservedQuantity) {
                  <small class="muted">({{ row.reservedQuantity | number }} reserved)</small>
                }
              </span>
              <span role="cell">{{ row.averageCost | currency: currency() }}</span>
              <span role="cell">
                <app-live-price [symbol]="row.symbol" [price]="row.marketPrice" [currency]="currency()" />
              </span>
              <span role="cell">{{ row.marketValue | currency: currency() }}</span>
              <span role="cell" class="pnl" [class.gain]="row.unrealisedPnl > 0" [class.loss]="row.unrealisedPnl < 0">
                {{ row.unrealisedPnl | currency: currency() }}
                <small>{{ row.unrealisedPnlRatio | percent: '1.1-1' }}</small>
              </span>
            </div>
          </cdk-virtual-scroll-viewport>
        } @else {
          <p class="none">{{ valued().length ? 'No positions match the filter.' : 'No positions yet.' }}</p>
        }

        <div class="row foot" role="row">
          <span role="cell">Total</span>
          <span role="cell"></span>
          <span role="cell"></span>
          <span role="cell"></span>
          <span role="cell" class="total">{{ totals().marketValue | currency: currency() }}</span>
          <span
            role="cell"
            class="pnl total"
            [class.gain]="totals().unrealisedPnl > 0"
            [class.loss]="totals().unrealisedPnl < 0"
          >
            {{ totals().unrealisedPnl | currency: currency() }}
          </span>
        </div>
      </div>
    </div>
  `,
  styles: `
    .toolbar {
      display: flex;
      align-items: center;
      gap: var(--space-3);
      margin-bottom: var(--space-3);
    }
    .toolbar input {
      max-width: 12rem;
    }
    .count {
      margin-left: auto;
      color: var(--muted);
      font-size: var(--text-sm);
    }
    /*
     * Six columns of figures do not fit a phone: the table scrolls sideways, the page does not.
     * The shaded edge shows there is more; the surface-coloured layer covers it at the end.
     */
    .scroller {
      overflow-x: auto;
      background:
        linear-gradient(to left, var(--surface) 50%, transparent) right / 4rem 100% no-repeat local,
        linear-gradient(to left, var(--shadow), transparent) right / 1.25rem 100% no-repeat scroll,
        var(--surface);
    }
    .table {
      min-width: 42rem;
    }
    .row {
      display: grid;
      grid-template-columns: 1fr 1.2fr 1fr 1fr 1.1fr 1.3fr;
      gap: var(--space-2);
      align-items: center;
      height: 44px;
      padding: 0 var(--space-4);
      border-bottom: 1px solid var(--border);
      font-variant-numeric: tabular-nums;
    }
    .row span:not(:first-child) {
      text-align: right;
    }
    .head {
      border-bottom-color: var(--border-strong);
      color: var(--muted);
      font-size: var(--text-sm);
    }
    .foot {
      height: 52px;
      border-bottom: 0;
      font-weight: 650;
    }
    .total {
      justify-self: end;
      border-bottom: 3px double var(--text);
    }
    .sort {
      all: unset;
      cursor: pointer;
    }
    .sort:hover {
      color: var(--text);
    }
    .sort:focus-visible {
      outline: 2px solid var(--accent);
      outline-offset: 2px;
    }
    .symbol {
      font-weight: 650;
    }
    .muted,
    .pnl small {
      color: var(--muted);
      margin-left: var(--space-1);
    }
    .gain {
      color: var(--success);
    }
    .loss {
      color: var(--danger);
    }
    .none {
      margin: 0;
      padding: var(--space-5) var(--space-4);
      color: var(--muted);
      border-bottom: 1px solid var(--border);
    }
  `,
})
export class PositionsTable {
  readonly positions = input.required<readonly PositionView[]>();
  readonly currency = input.required<string>();

  protected readonly columns = COLUMNS;
  protected readonly rowHeight = ROW_HEIGHT;

  protected readonly filter = signal('');
  protected readonly sort = signal<PositionSort>({ key: 'marketValue', direction: 'desc' });

  protected readonly valued = computed(() => this.positions().map(valuePosition));
  protected readonly rows = computed(() => sortPositions(filterPositions(this.valued(), this.filter()), this.sort()));
  protected readonly totals = computed(() => totalPositions(this.valued()));
  protected readonly viewportHeight = computed(() => Math.min(this.rows().length, MAX_VISIBLE_ROWS) * ROW_HEIGHT);

  protected sortBy(key: PositionSortKey): void {
    this.sort.update((current) => nextSort(current, key));
  }

  protected arrow(key: PositionSortKey): string {
    const sort = this.sort();
    return sort.key !== key ? '' : sort.direction === 'asc' ? ' ▲' : ' ▼';
  }

  protected ariaSort(key: PositionSortKey | null): string | null {
    const sort = this.sort();
    if (key === null) {
      return null;
    }

    return sort.key === key ? (sort.direction === 'asc' ? 'ascending' : 'descending') : 'none';
  }

  protected bySymbol(_: number, row: { symbol: string }): string {
    return row.symbol;
  }
}
