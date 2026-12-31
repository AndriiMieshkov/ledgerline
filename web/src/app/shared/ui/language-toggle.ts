import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { I18n, Language } from '../../core/i18n/i18n';

/** Named in the language it switches to, for the people who need it. */
const OTHER: Readonly<Record<Language, { readonly to: Language; readonly code: string; readonly label: string }>> = {
  en: { to: 'pl', code: 'PL', label: 'PL – zmień język na polski' },
  pl: { to: 'en', code: 'EN', label: 'EN – switch to English' },
};

@Component({
  selector: 'app-language-toggle',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button type="button" (click)="i18n.use(other().to)" [attr.lang]="other().to" [attr.aria-label]="other().label">
      {{ other().code }}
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
      font-size: var(--text-sm);
      font-weight: 600;
    }
  `,
})
export class LanguageToggle {
  protected readonly i18n = inject(I18n);
  protected readonly other = computed(() => OTHER[this.i18n.language()]);
}
