import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FieldTree, form, FormField, FormRoot, required } from '@angular/forms/signals';
import { DescribedByError, FieldError, focusFirstError } from './field-errors';

@Component({
  imports: [DescribedByError, FieldError, FormField, FormRoot],
  template: `
    <form [formRoot]="names">
      <input id="first" [formField]="names.first" />
      <app-field-error [field]="names.first" for="first" />
      <input id="last" [formField]="names.last" />
      <app-field-error [field]="names.last" for="last" />
    </form>
  `,
})
class Host {
  readonly model = signal({ first: 'Ada', last: '' });
  readonly names: FieldTree<{ first: string; last: string }> = form(
    this.model,
    (path) => {
      required(path.first, { message: 'First name?' });
      required(path.last, { message: 'Last name?' });
    },
    {
      submission: {
        action: async () => ({ kind: 'server', message: 'Taken.', fieldTree: this.names.last }),
        onInvalid: focusFirstError,
      },
    },
  );
}

describe('field errors', () => {
  async function render() {
    const fixture = TestBed.createComponent(Host);
    document.body.append(fixture.nativeElement);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    return {
      fixture,
      input: (id: string) => root.querySelector<HTMLInputElement>(`#${id}`)!,
      error: (id: string) => root.querySelector(`#${id}-error`),
      submit: async () => {
        root.querySelector('form')!.dispatchEvent(new Event('submit'));
        await fixture.whenStable();
      },
    };
  }

  it('say nothing before the user has been in the field', async () => {
    const { input, error } = await render();

    expect(error('last')).toBeNull();
    expect(input('last').hasAttribute('aria-invalid')).toBe(false);
    expect(input('last').hasAttribute('aria-describedby')).toBe(false);
  });

  it('are linked to their field, and the first one gets the focus', async () => {
    const { input, error, submit } = await render();

    await submit();

    expect(document.activeElement).toBe(input('last'));
    expect(input('last').getAttribute('aria-invalid')).toBe('true');
    expect(input('last').getAttribute('aria-describedby')).toBe(error('last')?.id);
    expect(error('last')?.textContent).toBe('Last name?');
    expect(input('first').hasAttribute('aria-invalid')).toBe(false);
  });

  it('from the server announce themselves', async () => {
    const { fixture, error, submit } = await render();
    fixture.componentInstance.model.set({ first: 'Ada', last: 'Lovelace' });
    await submit();

    expect(error('last')?.textContent).toBe('Taken.');
    expect(error('last')?.getAttribute('role')).toBe('alert');
  });
});
