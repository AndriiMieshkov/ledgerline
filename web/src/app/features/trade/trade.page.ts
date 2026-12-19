import { ChangeDetectionStrategy, Component } from '@angular/core';
import { EmptyState } from '../../shared/ui/empty-state';

/** Trader-only route; the order ticket lands here next. The API enforces the same role. */
@Component({
  selector: 'app-trade-page',
  imports: [EmptyState],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Trade</h1>
    <app-empty-state title="Order ticket coming next" message="Placing and cancelling orders arrives in the next release." />
  `,
})
export class TradePage {}
