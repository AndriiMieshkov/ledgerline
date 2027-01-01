import { ChangeDetectionStrategy, Component, computed, Directive, inject, input } from '@angular/core';
import { FieldTree, FormField } from '@angular/forms/signals';

/** The parts of a form field these helpers read, whatever its value type. */
type AnyField = () => {
  touched(): boolean;
  invalid(): boolean;
  errors(): readonly { readonly kind: string; readonly message?: string }[];
};

const errorId = (controlId: string) => `${controlId}-error`;

/** The first error of a field, once the user has been there. `for` is the id of its control. */
@Component({
  selector: 'app-field-error',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (error(); as shown) {
      <!-- The server answers while focus is on the button, so its errors must announce themselves. -->
      <p class="field-error" [id]="id()" [attr.role]="shown.kind === 'server' ? 'alert' : null">{{ shown.message }}</p>
    }
  `,
  styles: `
    :host {
      display: contents;
    }
  `,
})
export class FieldError {
  readonly field = input.required<AnyField>();
  readonly for = input.required<string>();

  protected readonly id = computed(() => errorId(this.for()));
  protected readonly error = computed(() => {
    const state = this.field()();
    return state.touched() && state.invalid() ? state.errors()[0] : undefined;
  });
}

/** Tells assistive technology that a control is invalid and where its error is; Signal Forms do not. */
@Directive({
  // Joins Angular's own attribute, so no field can forget it.
  // eslint-disable-next-line @angular-eslint/directive-selector
  selector: 'input[formField][id], select[formField][id]',
  host: {
    '[attr.aria-invalid]': 'invalid() ? "true" : null',
    '[attr.aria-describedby]': 'invalid() ? errorId : null',
  },
})
export class DescribedByError {
  private readonly bound = inject(FormField);

  protected readonly errorId = errorId(this.bound.element.id);
  protected readonly invalid = computed(() => this.bound.state().touched() && this.bound.state().invalid());
}

/** For `submission.onInvalid`: the next key press should fix the first problem, not look for it. */
export function focusFirstError(form: FieldTree<unknown>): void {
  form().errorSummary()[0]?.fieldTree().focusBoundControl();
}
