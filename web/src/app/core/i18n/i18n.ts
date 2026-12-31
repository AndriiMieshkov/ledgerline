import { DOCUMENT } from '@angular/common';
import { computed, inject, Injectable, signal } from '@angular/core';
import { en, Messages } from './messages.en';
import { pl } from './messages.pl';

export type Language = 'en' | 'pl';

/** A text chosen when it is shown, so it follows a later change of language. */
export type Text = (t: Messages) => string;

const MESSAGES: Readonly<Record<Language, Messages>> = { en, pl };

/**
 * The language of the app: the browser's first supported one until the user picks another. The
 * choice lives in memory, like the theme. Templates read `t()`, so a change re-renders them in place.
 */
@Injectable({ providedIn: 'root' })
export class I18n {
  private readonly document = inject(DOCUMENT);
  private readonly current = signal<Language>(preferred(this.document.defaultView?.navigator.languages ?? []));

  readonly language = this.current.asReadonly();
  readonly t = computed(() => MESSAGES[this.current()]);

  constructor() {
    this.markPage();
  }

  use(language: Language): void {
    this.current.set(language);
    this.markPage();
  }

  /** Screen readers pick their voice from this attribute, browsers their hyphenation and spell check. */
  private markPage(): void {
    this.document.documentElement.lang = this.current();
  }
}

export function preferred(languages: readonly string[]): Language {
  const supported = languages
    .map((tag) => tag.toLowerCase().split('-')[0])
    .find((language) => Object.hasOwn(MESSAGES, language));
  return (supported as Language | undefined) ?? 'en';
}
