import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { ValueRange } from '../../../core/api/generated/models';
import { Formats } from '../../../core/i18n/formats';
import { I18n } from '../../../core/i18n/i18n';
import { linePath, nearest, niceTicks, scaleFor, timeTicks, ValuePoint } from './value-series';

const RANGES: readonly ValueRange[] = ['Hour', 'Day', 'Week'];

const HOUR = 3_600_000;

/**
 * Presentational line chart of a portfolio's value. The SVG holds only the shapes and stretches to
 * the plot; text and the marker are HTML on top, so they never distort. Pointer and arrow keys read
 * single values, and the same values are available as a table.
 */
@Component({
  selector: 'app-value-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <header>
      <h2 id="value-title">{{ t().value.title }}</h2>
      <fieldset class="segmented">
        <legend class="visually-hidden">{{ t().value.range }}</legend>
        @for (option of ranges; track option) {
          <label>
            <input
              type="radio"
              name="value-range"
              class="visually-hidden"
              [value]="option"
              [checked]="option === range()"
              [attr.aria-label]="t().value.rangeName[option]"
              (change)="rangeChange.emit(option)"
            />
            <span aria-hidden="true">{{ t().value.rangeShort[option] }}</span>
          </label>
        }
      </fieldset>
    </header>

    @if (points().length > 1) {
      <div class="chart" [class.stale]="loading()">
        <div class="grid" aria-hidden="true">
          @for (tick of valueTicks(); track tick.value) {
            <span class="tick" [style.top.%]="tick.top">
              {{ format.money(tick.value, currency(), tickDigits()) }}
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
          [attr.aria-valuetext]="
            format.money(shown().value, currency()) + ', ' + format.date(shown().at, pointFormat())
          "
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
              <strong>{{ format.money(shown().value, currency()) }}</strong>
              {{ format.date(shown().at, pointFormat()) }}
            </p>
          }
        </div>

        <div class="times" aria-hidden="true">
          @for (tick of times(); track tick.at) {
            <span [style.left.%]="tick.left">{{ format.date(tick.at, axisFormat()) }}</span>
          }
        </div>
      </div>

      <details>
        <summary>{{ t().value.showTable }}</summary>
        <div class="values" tabindex="0" role="region" [attr.aria-label]="t().value.table">
          <table>
            <thead>
              <tr>
                <th scope="col">{{ t().value.time }}</th>
                <th scope="col">{{ t().value.title }}</th>
              </tr>
            </thead>
            <tbody>
              @for (row of newestFirst(); track row.at) {
                <tr>
                  <td>{{ format.date(row.at, pointFormat()) }}</td>
                  <td>{{ format.money(row.value, currency()) }}</td>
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
  protected readonly t = inject(I18n).t;
  protected readonly format = inject(Formats);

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
    this.valueTicks().every((tick) => Number.isInteger(tick.value)) ? 0 : 2,
  );
  protected readonly times = computed(() => {
    const points = this.points();
    return timeTicks(points[0].at, points[points.length - 1].at, 4).map((at) => ({ at, left: this.scale().x(at) }));
  });

  /** From the data, not the chosen range: a new portfolio has less history than a week. */
  private readonly span = computed(() => this.points()[this.points().length - 1].at - this.points()[0].at);
  protected readonly axisFormat = computed(() => (this.span() > 48 * HOUR ? 'day' : 'time'));
  protected readonly pointFormat = computed(() => (this.span() > 2 * HOUR ? 'dayTime' : 'time'));
  protected readonly emptyMessage = computed(() =>
    this.failed() ? this.t().value.failed : this.loading() ? this.t().value.loading : this.t().value.empty,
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
