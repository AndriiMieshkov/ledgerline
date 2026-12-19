import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { email, form, FormField, FormRoot, required } from '@angular/forms/signals';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthFacade } from '../../core/auth/auth.facade';
import { safeReturnUrl } from '../../core/auth/auth.guards';
import { ApiError } from '../../core/http/api-error';

@Component({
  selector: 'app-login-page',
  imports: [FormField, FormRoot],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login.page.html',
  styleUrl: './login.page.scss',
})
export class LoginPage {
  /** From the query string (component input binding); validated before use. */
  readonly returnUrl = input<string>();

  private readonly auth = inject(AuthFacade);
  private readonly router = inject(Router);

  protected readonly failure = signal<string | null>(null);

  private readonly credentials = signal({ email: '', password: '' });

  protected readonly loginForm = form(
    this.credentials,
    (path) => {
      required(path.email, { message: 'Enter your email.' });
      email(path.email, { message: 'Enter a valid email address.' });
      required(path.password, { message: 'Enter your password.' });
    },
    { submission: { action: () => this.signIn() } },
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

function messageFor(error: unknown): string {
  if (error instanceof ApiError && (error.status === 401 || error.status === 429)) {
    return error.title;
  }

  return error instanceof ApiError && error.status === 0 ? error.title : 'Sign-in failed. Please try again.';
}
