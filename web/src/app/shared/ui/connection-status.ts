import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ConnectionStatus } from '../../core/market/price.model';

const LABELS: Record<ConnectionStatus, string> = {
  idle: '',
  connecting: 'Connecting…',
  live: 'Live',
  reconnecting: 'Reconnecting…',
  offline: 'Offline',
};

/** Price-stream state in words; the dot only repeats it, so colour is never the only signal. */
@Component({
  selector: 'app-connection-status',
  template: `
    @if (label()) {
      <span class="status" [attr.data-status]="status()">
        <span class="dot" aria-hidden="true"></span>
        <span class="visually-hidden">Prices: </span>{{ label() }}
      </span>
    }
  `,
  styles: `
    .status {
      display: inline-flex;
      align-items: center;
      gap: 0.4rem;
      color: var(--muted);
      font-size: 0.85rem;
      white-space: nowrap;
    }

    .dot {
      width: 0.55rem;
      height: 0.55rem;
      border: 2px solid var(--muted);
      border-radius: 50%;
    }

    [data-status='live'] .dot {
      border-color: var(--success);
      background: var(--success);
    }

    [data-status='offline'] .dot {
      border-color: var(--danger);
    }

    .visually-hidden {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip-path: inset(50%);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConnectionStatusBadge {
  readonly status = input.required<ConnectionStatus>();
  protected readonly label = computed(() => LABELS[this.status()]);
}
