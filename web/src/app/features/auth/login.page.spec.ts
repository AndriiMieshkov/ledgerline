import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthFacade } from '../../core/auth/auth.facade';
import { ApiError } from '../../core/http/api-error';
import { I18n } from '../../core/i18n/i18n';
import { LoginPage } from './login.page';

describe('LoginPage', () => {
  let fixture: ComponentFixture<LoginPage>;
  let signIn: ReturnType<typeof vi.fn>;
  let navigate: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    signIn = vi.fn().mockReturnValue(of(undefined));
    await TestBed.configureTestingModule({
      imports: [LoginPage],
      providers: [provideRouter([]), { provide: AuthFacade, useValue: { signIn } }],
    }).compileComponents();
    navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(LoginPage);
    await fixture.whenStable();
  });

  const root = () => fixture.nativeElement as HTMLElement;

  async function type(selector: string, value: string): Promise<void> {
    const input = root().querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function submit(): Promise<void> {
    root().querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  it('shows field errors and does not call the API when the form is empty', async () => {
    await submit();

    expect(signIn).not.toHaveBeenCalled();
    expect(root().textContent).toContain('Enter your email.');
    expect(root().textContent).toContain('Enter your password.');
  });

  it('signs in and goes to the return url', async () => {
    fixture.componentRef.setInput('returnUrl', '/trade');
    await type('#email', 'trader@demo.ledgerline.dev');
    await type('#password', 'secret');

    await submit();

    expect(signIn).toHaveBeenCalledWith('trader@demo.ledgerline.dev', 'secret');
    expect(navigate).toHaveBeenCalledWith('/trade');
  });

  it('ignores a return url that leaves the site', async () => {
    fixture.componentRef.setInput('returnUrl', 'https://evil.example');
    await type('#email', 'trader@demo.ledgerline.dev');
    await type('#password', 'secret');

    await submit();

    expect(navigate).toHaveBeenCalledWith('/');
  });

  it('shows the server message on invalid credentials', async () => {
    signIn.mockReturnValue(
      throwError(() => new ApiError(401, 'auth.invalid_credentials', 'Invalid email or password.')),
    );
    await type('#email', 'trader@demo.ledgerline.dev');
    await type('#password', 'wrong');

    await submit();

    expect(root().querySelector('[role="alert"]')?.textContent).toContain('Invalid email or password.');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('translates messages that are already on screen', async () => {
    signIn.mockReturnValue(
      throwError(() => new ApiError(401, 'auth.invalid_credentials', 'Invalid email or password.')),
    );
    await type('#email', 'trader@demo.ledgerline.dev');
    await type('#password', 'wrong');
    await submit();
    await type('#email', '');

    TestBed.inject(I18n).use('pl');
    await fixture.whenStable();

    expect(root().querySelector('[role="alert"]')?.textContent).toContain('Nieprawidłowy adres e-mail lub hasło.');
    expect(root().querySelector('.field-error')?.textContent).toContain('Podaj adres e-mail.');
  });
});
