import { effect, inject, Injectable, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { I18n } from './i18n';
import { Messages } from './messages.en';

export type PageName = keyof Messages['pages'];

/** Routes name their page (`title: page('alerts')`); the browser title follows the language. */
@Injectable({ providedIn: 'root' })
export class TranslatedTitle extends TitleStrategy {
  private readonly page = signal<PageName | null>(null);

  constructor() {
    super();
    const title = inject(Title);
    const t = inject(I18n).t;
    effect(() => {
      const page = this.page();
      title.setTitle(page ? `${t().pages[page]} · Ledgerline` : 'Ledgerline');
    });
  }

  override updateTitle(snapshot: RouterStateSnapshot): void {
    this.page.set((this.buildTitle(snapshot) as PageName | undefined) ?? null);
  }
}

/** Checks the name at compile time; route titles are plain strings to the router. */
export function page(name: PageName): PageName {
  return name;
}
