import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** A titled placeholder for "nothing here" and "could not load"; actions go in the content slot. */
@Component({
  selector: 'app-empty-state',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="empty" [class.problem]="tone() === 'problem'">
      <h2>{{ title() }}</h2>
      @if (message()) {
        <p>{{ message() }}</p>
      }
      <ng-content />
    </section>
  `,
  styles: `
    .empty { padding: 2.5rem 1.5rem; border: 1px dashed var(--border); border-radius: 0.75rem; text-align: center; }
    .empty h2 { margin: 0 0 0.5rem; font-size: 1.05rem; }
    .empty p { margin: 0 0 1rem; color: var(--muted); }
    .problem { border-color: var(--danger); }
  `,
})
export class EmptyState {
  readonly title = input.required<string>();
  readonly message = input<string>();
  readonly tone = input<'neutral' | 'problem'>('neutral');
}
