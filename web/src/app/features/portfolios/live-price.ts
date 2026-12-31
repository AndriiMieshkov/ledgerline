import { ChangeDetectionStrategy, Component, inject, input, linkedSignal } from '@angular/core';
import { Formats } from '../../core/i18n/formats';
import { I18n } from '../../core/i18n/i18n';

interface Move {
  readonly symbol: string;
  /** Rounded to what is shown, so an invisible change shows no arrow. */
  readonly price: number;
  readonly direction: 'up' | 'down' | null;
  /** Counts changes; a new value recreates the element, which restarts the highlight. */
  readonly count: number;
}

/** A price with its last move: an arrow and a word say the direction, the short tint repeats it. */
@Component({
  selector: 'app-live-price',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @for (move of [move()]; track move.count) {
      <span class="price" [attr.data-move]="move.direction">
        @if (move.direction) {
          <span class="arrow" aria-hidden="true">{{ move.direction === 'up' ? '▲' : '▼' }}</span>
          <span class="visually-hidden">{{ t().portfolios.movedTo[move.direction] }} </span>
        }
        {{ format.money(move.price, currency()) }}
      </span>
    }
  `,
  styles: `
    .price {
      display: inline-block;
      padding: 0.1rem 0.3rem;
      margin-right: -0.3rem;
      border-radius: var(--radius-sm);
    }
    .arrow {
      font-size: 0.65rem;
    }
    [data-move='up'] {
      --move: var(--success);
    }
    [data-move='down'] {
      --move: var(--danger);
    }
    [data-move] {
      animation: tint 1s ease-out;
    }
    [data-move] .arrow {
      color: var(--move);
    }
    @keyframes tint {
      from {
        background: color-mix(in srgb, var(--move) 25%, transparent);
      }
    }
    @media (prefers-reduced-motion: reduce) {
      [data-move] {
        animation: none;
      }
    }
  `,
})
export class LivePrice {
  protected readonly t = inject(I18n).t;
  protected readonly format = inject(Formats);

  readonly symbol = input.required<string>();
  readonly price = input.required<number>();
  readonly currency = input.required<string>();

  protected readonly move = linkedSignal<{ symbol: string; price: number }, Move>({
    source: () => ({ symbol: this.symbol(), price: Math.round(this.price() * 100) / 100 }),
    computation: ({ symbol, price }, previous) => {
      const last = previous?.value;
      // Virtual scroll reuses rows, so another symbol's price is not a move.
      if (last?.symbol !== symbol) {
        return { symbol, price, direction: null, count: (last?.count ?? 0) + 1 };
      }

      return price === last.price
        ? last
        : { symbol, price, direction: price > last.price ? 'up' : 'down', count: last.count + 1 };
    },
  });
}
