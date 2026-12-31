import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { I18n } from '../../core/i18n/i18n';
import { ThemeStore } from '../../core/ui/theme.store';

@Component({
  selector: 'app-theme-toggle',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button
      type="button"
      (click)="store.toggle()"
      [attr.aria-label]="store.theme() === 'dark' ? t().shell.lightTheme : t().shell.darkTheme"
    >
      <svg viewBox="0 0 16 16" width="16" height="16" aria-hidden="true">
        <circle cx="8" cy="8" r="6.25" fill="none" stroke="currentColor" stroke-width="1.5" />
        <path d="M8 1.75a6.25 6.25 0 0 1 0 12.5z" fill="currentColor" />
      </svg>
    </button>
  `,
  styles: `
    button {
      display: grid;
      place-items: center;
      width: 2.25rem;
      height: 2.25rem;
      padding: 0;
      border-color: transparent;
      background: none;
      color: var(--muted);
    }
  `,
})
export class ThemeToggle {
  protected readonly t = inject(I18n).t;
  protected readonly store = inject(ThemeStore);
}
