import { DOCUMENT } from '@angular/common';
import { computed, inject, Injectable, signal } from '@angular/core';

export type Theme = 'light' | 'dark';

/** Follows the system theme until the user picks one. The choice lives in memory, like the session. */
@Injectable({ providedIn: 'root' })
export class ThemeStore {
  private readonly document = inject(DOCUMENT);
  private readonly systemDark = this.document.defaultView?.matchMedia?.('(prefers-color-scheme: dark)');
  private readonly system = signal<Theme>(this.systemDark?.matches ? 'dark' : 'light');
  private readonly chosen = signal<Theme | null>(null);

  readonly theme = computed(() => this.chosen() ?? this.system());

  constructor() {
    this.systemDark?.addEventListener('change', ({ matches }) => this.system.set(matches ? 'dark' : 'light'));
  }

  toggle(): void {
    const next = this.theme() === 'dark' ? 'light' : 'dark';
    this.chosen.set(next);
    this.document.documentElement.dataset['theme'] = next;
  }
}
