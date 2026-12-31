import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { ValueRange } from '../../../core/api/generated/models';
import { linePath, nearest, niceTicks, scaleFor, timeTicks, ValuePoint } from './value-series';

const RANGES: readonly { readonly value: ValueRange; readonly label: string; readonly name: string }[] = [
  { value: 'Hour', label: '1H', name: 'Past hour' },
  { value: 'Day', label: '1D', name: 'Past day' },
  { value: 'Week', label: '1W', name: 'Past week' },
];

const HOUR = 3_600_000;

/**
 * Presentational line chart of a portfolio's value. The SVG holds only the shapes and stretches to
 * the plot; text and the marker are HTML on top, so they never distort. Pointer and arrow keys read
 * single values, and the same values are available as a table.
 */
@Component({
  selector: 'app-value-chart',
  imports: [CurrencyPipe, DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <header>
      <h2 id="value-title">Value</h2>
      <fieldset class="segmented">
        <legend class="visually-hidden">Time range</legend>
        @for (option of ranges; track option.value) {
          <label>
            <input
              type="radio"
              name="value-range"
              class="visually-hidden"
              [value]="option.value"
              [checked]="option.value === range()"
              [attr.aria-label]="option.name"
              (change)="rangeChange.emit(option.value)"
            />
            <span aria-hidden="true">{{ option.label }}</span>
          </label>
        }
      </fieldset>
    </header>

    @if (points().length > 1) {
      <div class="chart" [class.stale]="loading()">
        <div class="grid" aria-hidden="true">
          @for (tick of valueTicks(); track tick.value) {
            <span class="tick" [style.top.%]="tick.top">
              {{ tick.value | currency: currency() : 'symbol' : tickDigits() }}
            </span>
          }
        </div>

        <div
          class="plot"
          role="slider"
          tabindex="0"
          aria-labelledby="value-title"
          aria-orientation="horizontal"
          aria-valuemin="1"
          [attr.aria-valuemax]="points().length"
          [attr.aria-valuenow]="index() + 1"
          [attr.aria-valuetext]="(shown().value | currency: currency()) + ', ' + (shown().at | date: pointFormat())"
          (pointermove)="point($event)"
          (pointerdown)="point($event)"
          (pointerleave)="selected.set(null)"
          (blur)="selected.set(null)"
          (keydown)="step($event)"
        >
          <svg class="area" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
            <path [attr.d]="area()" />
          </svg>
          <svg class="line" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
            <path [attr.d]="line()" />
          </svg>
          @if (selected() !== null) {
            <span class="crosshair" [style.left.%]="marker().left"></span>
          }
          <span class="dot" [style.left.%]="marker().left" [style.top.%]="marker().top"></span>
          @if (selected() !== null) {
            <p class="readout" aria-hidden="true" [style.left.%]="marker().left" [style.--shift]="-marker().left + '%'">
              <strong>{{ shown().value | currency: currency() }}</strong>
              {{ shown().at | date: pointFormat() }}
            </p>
          }
        </div>

        <div class="times" aria-hidden="true">
          @for (tick of times(); track tick.at) {
            <span [style.left.%]="tick.left">{{ tick.at | date: axisFormat() }}</span>
          }
        </div>
      </div>

      <details>
        <summary>Show as table</summary>
        <div class="values" tabindex="0" role="region" aria-label="Values table">
          <table>
            <thead>
              <tr>
                <th scope="col">Time</th>
                <th scope="col">Value</th>
              </tr>
            </thead>
            <tbody>
              @for (row of newestFirst(); track row.at) {
                <tr>
                  <td>{{ row.at | date: pointFormat() }}</td>
                  <td>{{ row.value | currency: currency() }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </details>
    } @else {
      <p class="hint empty">
        {{ emptyMessage() }}
      </p>
    }
  `,
  styleUrl: './value-chart.scss',
})
export class ValueChart {
  /** Oldest first; the last one is the value now. */
  readonly points = input.required<readonly ValuePoint[]>();
  readonly range = input.required<ValueRange>();
  readonly currency = input.required<string>();
  /** Another range is on its way: the old drawing stays, dimmed, instead of a jump. */
  readonly loading = input(false);
  readonly failed = input(false);
  readonly rangeChange = output<ValueRange>();

  protected readonly ranges = RANGES;

  /** The point being read; null means the newest. */
  protected readonly selected = signal<number | null>(null);
  protected readonly index = computed(() => Math.min(this.selected() ?? Infinity, this.points().length - 1));
  protected readonly shown = computed(() => this.points()[this.index()]);

  private readonly scale = computed(() => scaleFor(this.points()));
  protected readonly line = computed(() => linePath(this.points(), this.scale()));
  protected readonly area = computed(() => `${this.line()}L100 100L0 100Z`);
  protected readonly marker = computed(() => {
    const { at, value } = this.shown();
    return { left: this.scale().x(at), top: this.scale().y(value) };
  });

  protected readonly valueTicks = computed(() => {
    const { min, max, y } = this.scale();
    return niceTicks(min, max, 4).map((value) => ({ value, top: y(value) }));
  });
  protected readonly tickDigits = computed(() =>
    this.valueTicks().every((tick) => Number.isInteger(tick.value)) ? '1.0-0' : '1.2-2',
  );
  protected readonly times = computed(() => {
    const points = this.points();
    return timeTicks(points[0].at, points[points.length - 1].at, 4).map((at) => ({ at, left: this.scale().x(at) }));
  });

  /** From the data, not the chosen range: a new portfolio has less history than a week. */
  private readonly span = computed(() => this.points()[this.points().length - 1].at - this.points()[0].at);
  protected readonly axisFormat = computed(() => (this.span() > 48 * HOUR ? 'd MMM' : 'HH:mm'));
  protected readonly pointFormat = computed(() => (this.span() > 2 * HOUR ? 'd MMM, HH:mm' : 'HH:mm'));
  protected readonly emptyMessage = computed(() =>
    this.failed()
      ? 'The value history could not be loaded.'
      : this.loading()
        ? 'Loading value history…'
        : 'The chart starts once a few minutes of values are stored.',
  );
  protected readonly newestFirst = computed(() => [...this.points()].reverse());

  protected point(event: PointerEvent): void {
    const box = (event.currentTarget as HTMLElement).getBoundingClientRect();
    if (box.width > 0) {
      this.selected.set(nearest(this.points(), (event.clientX - box.left) / box.width));
    }
  }

  protected step(event: KeyboardEvent): void {
    const last = this.points().length - 1;
    const page = Math.max(1, Math.round(last / 10));
    const target = {
      ArrowLeft: this.index() - 1,
      ArrowDown: this.index() - 1,
      ArrowRight: this.index() + 1,
      ArrowUp: this.index() + 1,
      PageDown: this.index() - page,
      PageUp: this.index() + page,
      Home: 0,
      End: last,
    }[event.key];
    if (target !== undefined) {
      event.preventDefault();
      this.selected.set(Math.min(Math.max(target, 0), last));
    }
  }
}
