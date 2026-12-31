import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18n } from '../../core/i18n/i18n';
import { ConnectionStatus } from '../../core/market/price.model';

/** Price-stream state in words; the dot only repeats it, so colour is never the only signal. */
@Component({
  selector: 'app-connection-status',
  template: `
    @if (label()) {
      <span class="status" [attr.data-status]="status()">
        <span class="dot" aria-hidden="true"></span>
        <span class="visually-hidden">{{ t().shell.prices }} </span>{{ label() }}
      </span>
    }
  `,
  styles: `
    .status {
      display: inline-flex;
      align-items: center;
      gap: var(--space-2);
      color: var(--muted);
      font-size: var(--text-sm);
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
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConnectionStatusBadge {
  protected readonly t = inject(I18n).t;
  readonly status = input.required<ConnectionStatus>();
  protected readonly label = computed(() => this.t().shell.status[this.status()]);
}
