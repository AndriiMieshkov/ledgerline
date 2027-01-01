import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { applyWhen, form, FormField, FormRoot, min, required, validate, ValidationError } from '@angular/forms/signals';
import { firstValueFrom } from 'rxjs';
import { Formats } from '../../core/i18n/formats';
import { I18n, Text } from '../../core/i18n/i18n';
import { ApiError } from '../../core/http/api-error';
import { ToastService } from '../../core/ui/toast.service';
import { DescribedByError, FieldError, focusFirstError } from '../../shared/forms/field-errors';
import { Icon } from '../../shared/ui/icon';
import { InstrumentView, OrderSide, OrderType, OrderView, PositionView } from '../portfolios/portfolio.adapter';
import { PortfolioApi } from '../portfolios/portfolio.api';
import { IdempotencyKey } from './idempotency-key';
import { orderText } from './order-text';

export interface TicketModel {
  symbol: string;
  side: OrderSide;
  type: OrderType;
  quantity: number;
  limitPrice: number | null;
}

/** Server validation keys that have a field on the ticket. */
const TICKET_FIELDS = ['symbol', 'side', 'type', 'quantity', 'limitPrice'] as const;
type TicketField = (typeof TICKET_FIELDS)[number];

/**
 * Order ticket (Signal Forms). Cross-field rules mirror the server's: a limit order needs a price,
 * a buy must fit the available cash, a sell the available shares. The server stays the authority:
 * its field errors land on the matching fields and its rule errors show above the button.
 */
@Component({
  selector: 'app-order-ticket',
  imports: [DescribedByError, FieldError, FormField, FormRoot, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './order-ticket.html',
  styleUrl: './order-ticket.scss',
})
export class OrderTicket {
  readonly portfolioId = input.required<string>();
  readonly currency = input.required<string>();
  readonly instruments = input.required<readonly InstrumentView[]>();
  readonly availableCash = input.required<number>();
  readonly positions = input.required<readonly PositionView[]>();

  readonly placed = output<OrderView>();
  /** The portfolio changed elsewhere (409): the page should offer a reload. */
  readonly conflict = output<void>();
  readonly closed = output<void>();

  protected readonly t = inject(I18n).t;
  protected readonly format = inject(Formats);
  private readonly api = inject(PortfolioApi);
  private readonly toasts = inject(ToastService);

  /** Created when the ticket opens; see {@link IdempotencyKey} for when it changes. */
  private readonly key = new IdempotencyKey();

  protected readonly sides: readonly OrderSide[] = ['Buy', 'Sell'];
  protected readonly failure = signal<Text | null>(null);

  private readonly model = signal<TicketModel>({
    symbol: '',
    side: 'Buy',
    type: 'Market',
    quantity: 1,
    limitPrice: null,
  });

  protected readonly instrument = computed(() => this.instruments().find((i) => i.symbol === this.model().symbol));

  /** The price the server reserves cash at: the limit, or the reference price for a market order. */
  protected readonly estimatedPrice = computed(() => {
    const { type, limitPrice } = this.model();
    return type === 'Limit' ? limitPrice : (this.instrument()?.referencePrice ?? null);
  });

  protected readonly estimatedValue = computed(() => {
    const price = this.estimatedPrice();
    const quantity = this.model().quantity;
    return price && quantity > 0 ? Math.round(price * quantity * 100) / 100 : null;
  });

  protected readonly heldAvailable = computed(
    () => this.positions().find((p) => p.symbol === this.model().symbol)?.availableQuantity ?? 0,
  );

  protected readonly ticket = form(
    this.model,
    (path) => {
      required(path.symbol, { message: () => this.t().ticket.instrumentRequired });
      required(path.quantity, { message: () => this.t().ticket.quantityRequired });
      min(path.quantity, 1, { message: () => this.t().ticket.quantityMin });
      validate(path.quantity, ({ value }) =>
        Number.isInteger(value()) ? undefined : { kind: 'integer', message: this.t().ticket.quantityWhole },
      );

      applyWhen(
        path,
        ({ value }) => value().type === 'Limit',
        (limit) => {
          required(limit.limitPrice, { message: () => this.t().ticket.limitRequired });
          min(limit.limitPrice, 0.0001, { message: () => this.t().ticket.limitPositive });
        },
      );

      // Cross-field: quantity against cash (buy) or shares (sell), using side, type and price.
      validate(path.quantity, ({ valueOf }) => {
        const quantity = valueOf(path.quantity);
        if (!(quantity > 0)) {
          return undefined;
        }

        if (valueOf(path.side) === 'Sell') {
          const held = this.heldAvailable();
          return quantity > held
            ? {
                kind: 'holdings',
                message: held ? this.t().ticket.holdings(this.format.number(held)) : this.t().ticket.noHoldings,
              }
            : undefined;
        }

        const value = this.estimatedValue();
        return value !== null && value > this.availableCash()
          ? { kind: 'cash', message: this.t().ticket.cash }
          : undefined;
      });
    },
    { submission: { action: () => this.submit(), onInvalid: focusFirstError } },
  );

  protected readonly isLimit = computed(() => this.model().type === 'Limit');

  constructor() {
    // The ticket opens on request, so the next key press belongs to it.
    afterNextRender(() => this.ticket.symbol().focusBoundControl());
  }

  protected close(): void {
    this.closed.emit();
  }

  private async submit(): Promise<ValidationError.WithOptionalFieldTree[] | undefined> {
    this.failure.set(null);
    const { symbol, side, type, quantity, limitPrice } = this.model();
    const request = {
      portfolioId: this.portfolioId(),
      symbol,
      side,
      type,
      quantity,
      limitPrice: type === 'Limit' ? limitPrice : null,
    };

    try {
      const order = await firstValueFrom(this.api.placeOrder(request, this.key.current));
      this.key.settle();
      const text = orderText(order, this.format);
      this.toasts.success(
        order.status === 'Filled'
          ? this.t().orders.filledToast(text, this.format.money(order.fillPrice, this.currency()))
          : this.t().orders.openToast(text, this.format.money(order.limitPrice, this.currency())),
      );
      this.model.update((m) => ({ ...m, quantity: 1, limitPrice: null }));
      this.ticket().reset();
      this.placed.emit(order);
      return undefined;
    } catch (error) {
      this.key.settle(error);
      return this.toFieldErrors(error);
    }
  }

  /** Maps a failure: field errors onto fields, everything else to a message above the button. */
  private toFieldErrors(error: unknown): ValidationError.WithOptionalFieldTree[] | undefined {
    if (!(error instanceof ApiError)) {
      this.failure.set((t) => t.ticket.notSent);
      return undefined;
    }

    if (error.status === 409 && error.code !== 'idempotency.in_progress') {
      this.failure.set((t) => t.ticket.changed);
      this.conflict.emit();
      return undefined;
    }

    if (error.code === 'idempotency.key_reused') {
      this.failure.set((t) => t.ticket.uncertain);
      return undefined;
    }

    const onFields = Object.entries(error.fieldErrors)
      .filter((entry): entry is [TicketField, readonly string[]] =>
        (TICKET_FIELDS as readonly string[]).includes(entry[0]),
      )
      .flatMap(([field, messages]) =>
        messages.map((text) => ({
          kind: 'server',
          message: this.t().errors.field(text),
          fieldTree: this.ticket[field],
        })),
      );

    if (onFields.length === 0 || onFields.length < Object.keys(error.fieldErrors).length) {
      const safe = IdempotencyKey.isUncertain(error);
      this.failure.set((t) => {
        const message = t.errors.api(error.code, error.title);
        return safe ? `${message} ${t.ticket.safeToRepeat}` : message;
      });
    }

    return onFields.length ? onFields : undefined;
  }
}
