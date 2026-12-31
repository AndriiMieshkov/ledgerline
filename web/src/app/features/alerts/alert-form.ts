import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { form, FormField, FormRoot, min, required, validate, ValidationError } from '@angular/forms/signals';
import { firstValueFrom } from 'rxjs';
import { AlertDirection, isReached } from '../../core/alerts/alert.model';
import { AlertStore } from '../../core/alerts/alert.store';
import { describe } from '../../core/errors/describe';
import { ApiError } from '../../core/http/api-error';
import { Formats } from '../../core/i18n/formats';
import { I18n, Text } from '../../core/i18n/i18n';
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
  imports: [FormField, FormRoot],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <form class="panel" [formRoot]="alert" novalidate aria-labelledby="alert-form-title">
      <h2 id="alert-form-title">{{ t().alerts.new }}</h2>
      <div class="fields">
        <div class="field">
          <label for="alert-symbol">{{ t().common.instrument }}</label>
          <select id="alert-symbol" [formField]="alert.symbol">
            <option value="" disabled>{{ t().common.choose }}</option>
            @for (item of instruments(); track item.symbol) {
              <option [value]="item.symbol">{{ item.symbol }} · {{ item.name }}</option>
            }
          </select>
          @if (instrument(); as selected) {
            <p class="hint">{{ t().alerts.now(format.money(selected.referencePrice, selected.currency)) }}</p>
          }
          @if (alert.symbol().touched() && alert.symbol().invalid()) {
            <p class="field-error">{{ alert.symbol().errors()[0]?.message }}</p>
          }
        </div>
        <div class="field">
          <label for="alert-direction">{{ t().alerts.when }}</label>
          <select id="alert-direction" [formField]="alert.direction">
            <option value="Above">{{ t().alerts.direction.Above }}</option>
            <option value="Below">{{ t().alerts.direction.Below }}</option>
          </select>
        </div>
        <div class="field">
          <label for="alert-price">{{ t().alerts.target }}</label>
          <input id="alert-price" type="number" step="0.01" inputmode="decimal" [formField]="alert.targetPrice" />
          @if (alert.targetPrice().touched() && alert.targetPrice().invalid()) {
            <p class="field-error">{{ alert.targetPrice().errors()[0]?.message }}</p>
          }
        </div>
      </div>
      @if (failure(); as message) {
        <p class="form-error" role="alert">{{ message(t()) }}</p>
      }
      <button type="submit" class="primary" [disabled]="alert().submitting()">
        {{ alert().submitting() ? t().alerts.creating : t().alerts.create }}
      </button>
    </form>
  `,
  styles: `
    .fields {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr));
      gap: 0 var(--space-4);
      align-items: start;
    }
  `,
})
export class AlertForm {
  readonly instruments = input.required<readonly InstrumentView[]>();

  protected readonly t = inject(I18n).t;
  protected readonly format = inject(Formats);
  private readonly store = inject(AlertStore);
  private readonly model = signal<AlertModel>({ symbol: '', direction: 'Above', targetPrice: null });

  protected readonly failure = signal<Text | null>(null);
  protected readonly instrument = computed(() => this.instruments().find((i) => i.symbol === this.model().symbol));

  protected readonly alert = form(
    this.model,
    (path) => {
      required(path.symbol, { message: () => this.t().ticket.instrumentRequired });
      required(path.targetPrice, { message: () => this.t().alerts.priceRequired });
      min(path.targetPrice, 0.0001, { message: () => this.t().alerts.pricePositive });
      validate(path.targetPrice, ({ value, valueOf }) => {
        const target = value();
        const now = this.instrument()?.referencePrice;
        return target !== null && now !== undefined && isReached(valueOf(path.direction), target, now)
          ? { kind: 'reached', message: this.t().alerts.alreadyReached }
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
        (errors[field] ?? []).map((text) => ({
          kind: 'server',
          message: this.t().errors.field(text),
          fieldTree: this.alert[field],
        })),
      );
      if (onFields.length === 0) {
        this.failure.set((t) => describe(error, t));
      }

      return onFields.length ? onFields : undefined;
    }
  }
}
