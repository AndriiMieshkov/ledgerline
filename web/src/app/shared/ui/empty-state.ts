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
    .empty {
      padding: var(--space-6) var(--space-5);
      border: 1px dashed var(--border-strong);
      border-radius: var(--radius-md);
      text-align: center;
    }
    .empty h2 {
      margin: 0 0 var(--space-1);
    }
    .empty p {
      margin: 0 0 var(--space-4);
      color: var(--muted);
    }
    .empty p:last-child {
      margin: 0;
    }
    .problem {
      border: 1px solid var(--danger);
      background: var(--danger-soft);
    }
    .problem p {
      color: var(--text);
    }
  `,
})
export class EmptyState {
  readonly title = input.required<string>();
  readonly message = input<string>();
  readonly tone = input<'neutral' | 'problem'>('neutral');
}
