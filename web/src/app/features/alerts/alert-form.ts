import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { form, FormField, FormRoot, min, required, validate, ValidationError } from '@angular/forms/signals';
import { firstValueFrom } from 'rxjs';
import { AlertDirection, isReached } from '../../core/alerts/alert.model';
import { AlertStore } from '../../core/alerts/alert.store';
import { describe } from '../../core/errors/global-error-handler';
import { ApiError } from '../../core/http/api-error';
import { InstrumentView } from '../portfolios/portfolio.adapter';

interface AlertModel {
  symbol: string;
  direction: AlertDirection;
  targetPrice: number | null;
}

const FIELDS = ['symbol', 'direction', 'targetPrice'] as const;

/** Creates an alert. The rules mirror the server's, which stays the authority. */
@Component({
  selector: 'app-alert-form',
  imports: [CurrencyPipe, FormField, FormRoot],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <form class="card" [formRoot]="alert" novalidate aria-labelledby="alert-form-title">
      <h2 id="alert-form-title">New alert</h2>
      <div class="fields">
        <div class="field">
          <label for="alert-symbol">Instrument</label>
          <select id="alert-symbol" [formField]="alert.symbol">
            <option value="" disabled>Choose…</option>
            @for (item of instruments(); track item.symbol) {
              <option [value]="item.symbol">{{ item.symbol }} · {{ item.name }}</option>
            }
          </select>
          @if (instrument(); as selected) {
            <p class="hint">Now {{ selected.referencePrice | currency: selected.currency }}</p>
          }
          @if (alert.symbol().touched() && alert.symbol().invalid()) {
            <p class="field-error">{{ alert.symbol().errors()[0]?.message }}</p>
          }
        </div>
        <div class="field">
          <label for="alert-direction">When the price is</label>
          <select id="alert-direction" [formField]="alert.direction">
            <option value="Above">At or above</option>
            <option value="Below">At or below</option>
          </select>
        </div>
        <div class="field">
          <label for="alert-price">Target price</label>
          <input id="alert-price" type="number" step="0.01" inputmode="decimal" [formField]="alert.targetPrice" />
          @if (alert.targetPrice().touched() && alert.targetPrice().invalid()) {
            <p class="field-error">{{ alert.targetPrice().errors()[0]?.message }}</p>
          }
        </div>
      </div>
      @if (failure(); as message) {
        <p class="form-error" role="alert">{{ message }}</p>
      }
      <button type="submit" class="primary" [disabled]="alert().submitting()">
        {{ alert().submitting() ? 'Creating…' : 'Create alert' }}
      </button>
    </form>
  `,
  styles: `
    .card {
      padding: 1.25rem;
      border: 1px solid var(--border);
      border-radius: 0.75rem;
      background: var(--surface);
    }
    h2 {
      margin: 0 0 1rem;
      font-size: 1.05rem;
    }
    .fields {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr));
      gap: 0 1rem;
      align-items: start;
    }
    input,
    select {
      width: 100%;
      min-width: 0;
    }
  `,
})
export class AlertForm {
  readonly instruments = input.required<readonly InstrumentView[]>();

  private readonly store = inject(AlertStore);
  private readonly model = signal<AlertModel>({ symbol: '', direction: 'Above', targetPrice: null });

  protected readonly failure = signal<string | null>(null);
  protected readonly instrument = computed(() => this.instruments().find((i) => i.symbol === this.model().symbol));

  protected readonly alert = form(
    this.model,
    (path) => {
      required(path.symbol, { message: 'Choose an instrument.' });
      required(path.targetPrice, { message: 'Enter a price.' });
      min(path.targetPrice, 0.0001, { message: 'The price must be positive.' });
      validate(path.targetPrice, ({ value, valueOf }) => {
        const target = value();
        const now = this.instrument()?.referencePrice;
        return target !== null && now !== undefined && isReached(valueOf(path.direction), target, now)
          ? { kind: 'reached', message: 'The price has already reached this level.' }
          : undefined;
      });
    },
    { submission: { action: () => this.submit() } },
  );

  private async submit(): Promise<ValidationError.WithOptionalFieldTree[] | undefined> {
    this.failure.set(null);
    const { symbol, direction, targetPrice } = this.model();
    try {
      await firstValueFrom(this.store.create({ symbol, direction, targetPrice: targetPrice ?? 0 }));
      this.model.update((m) => ({ ...m, targetPrice: null }));
      this.alert().reset();
      return undefined;
    } catch (error) {
      const errors = error instanceof ApiError ? error.fieldErrors : {};
      const onFields = FIELDS.flatMap((field) =>
        (errors[field] ?? []).map((message) => ({ kind: 'server', message, fieldTree: this.alert[field] })),
      );
      if (onFields.length === 0) {
        this.failure.set(describe(error));
      }

      return onFields.length ? onFields : undefined;
    }
  }
}
