import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { email, form, FormField, FormRoot, required } from '@angular/forms/signals';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthFacade } from '../../core/auth/auth.facade';
import { safeReturnUrl } from '../../core/auth/auth.guards';
import { I18n, Text } from '../../core/i18n/i18n';
import { ApiError } from '../../core/http/api-error';
import { DescribedByError, FieldError, focusFirstError } from '../../shared/forms/field-errors';

@Component({
  selector: 'app-login-page',
  imports: [DescribedByError, FieldError, FormField, FormRoot],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login.page.html',
  styleUrl: './login.page.scss',
})
export class LoginPage {
  /** From the query string (component input binding); validated before use. */
  readonly returnUrl = input<string>();

  protected readonly t = inject(I18n).t;
  private readonly auth = inject(AuthFacade);
  private readonly router = inject(Router);

  protected readonly failure = signal<Text | null>(null);

  private readonly credentials = signal({ email: '', password: '' });

  protected readonly loginForm = form(
    this.credentials,
    (path) => {
      required(path.email, { message: () => this.t().signIn.emailRequired });
      email(path.email, { message: () => this.t().signIn.emailInvalid });
      required(path.password, { message: () => this.t().signIn.passwordRequired });
    },
    { submission: { action: () => this.signIn(), onInvalid: focusFirstError } },
  );

  private async signIn(): Promise<void> {
    this.failure.set(null);
    const { email: address, password } = this.credentials();
    try {
      await firstValueFrom(this.auth.signIn(address.trim(), password));
      await this.router.navigateByUrl(safeReturnUrl(this.returnUrl()));
    } catch (error) {
      this.failure.set(messageFor(error));
    }
  }
}

/** Wrong credentials, too many attempts and no connection explain themselves; the rest stays vague. */
function messageFor(error: unknown): Text {
  return error instanceof ApiError && [0, 401, 429].includes(error.status)
    ? (t) => t.errors.api(error.code, error.title)
    : (t) => t.signIn.failed;
}
