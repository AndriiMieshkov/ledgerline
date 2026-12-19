import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ToastService } from '../../core/ui/toast.service';

@Component({
  selector: 'app-toast-outlet',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="toasts" aria-live="polite" role="status">
      @for (toast of toastService.toasts(); track toast.id) {
        <div class="toast" [class]="toast.kind">
          <span>{{ toast.message }}</span>
          <button type="button" aria-label="Dismiss" (click)="toastService.dismiss(toast.id)">×</button>
        </div>
      }
    </div>
  `,
  styles: `
    .toasts { position: fixed; right: 1rem; bottom: 1rem; display: grid; gap: 0.5rem; z-index: 10; max-width: min(28rem, calc(100vw - 2rem)); }
    .toast {
      display: flex; gap: 1rem; align-items: start; justify-content: space-between;
      padding: 0.75rem 1rem; border-radius: 0.5rem; background: var(--surface); border: 1px solid var(--border);
      box-shadow: 0 4px 16px rgb(0 0 0 / 8%);
    }
    .toast.error { border-color: var(--danger); }
    .toast.success { border-color: var(--success); }
    button { border: 0; background: none; font-size: 1.1rem; line-height: 1; cursor: pointer; color: var(--muted); }
  `,
})
export class ToastOutlet {
  protected readonly toastService = inject(ToastService);
}
