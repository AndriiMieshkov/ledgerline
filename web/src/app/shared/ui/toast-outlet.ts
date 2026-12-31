import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Icon } from './icon';
import { I18n } from '../../core/i18n/i18n';
import { ToastService } from '../../core/ui/toast.service';

@Component({
  selector: 'app-toast-outlet',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="toasts" aria-live="polite" role="status">
      @for (toast of toastService.toasts(); track toast.id) {
        <div class="toast" [class]="toast.kind">
          @if (toast.kind !== 'info') {
            <app-icon class="kind" [name]="toast.kind === 'success' ? 'check' : 'warning'" />
          }
          <span class="message">{{ toast.message }}</span>
          <button type="button" [attr.aria-label]="t().shell.dismiss" (click)="toastService.dismiss(toast.id)">
            <app-icon name="close" />
          </button>
        </div>
      }
    </div>
  `,
  styles: `
    .toasts {
      position: fixed;
      right: var(--space-4);
      bottom: var(--space-4);
      display: grid;
      gap: var(--space-2);
      z-index: 10;
      width: min(26rem, calc(100vw - 2rem));
    }
    .toast {
      display: flex;
      gap: var(--space-3);
      align-items: start;
      padding: var(--space-3) var(--space-4);
      border: 1px solid var(--border-strong);
      border-radius: var(--radius-md);
      background: var(--surface);
      box-shadow: 0 6px 20px var(--shadow);
    }
    .toast.error {
      border-color: var(--danger);
      background: var(--danger-soft);
    }
    .toast.success {
      border-color: var(--success);
      background: var(--success-soft);
    }
    .message {
      flex: 1;
    }
    button {
      padding: 0 var(--space-1);
      border: 0;
      background: none;
      line-height: 1;
      color: inherit;
    }
    .kind,
    .toast button {
      margin-top: 0.25rem;
    }
    .success .kind {
      color: var(--success);
    }
    .error .kind {
      color: var(--danger);
    }
  `,
})
export class ToastOutlet {
  protected readonly t = inject(I18n).t;
  protected readonly toastService = inject(ToastService);
}
