import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { concat, NEVER, of } from 'rxjs';
import { App } from './app';
import { SessionStore } from './core/auth/session.store';
import { tokenResponse } from './core/auth/testing';
import { PriceConnection } from './core/market/price-connection';

describe('App shell', () => {
  const open = vi.fn();

  beforeEach(async () => {
    open.mockReset().mockReturnValue(NEVER);
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: PriceConnection, useValue: { open } },
      ],
    }).compileComponents();
  });

  async function render(roles?: string[]): Promise<HTMLElement> {
    if (roles) {
      TestBed.inject(SessionStore).signIn(tokenResponse('t', roles));
    }

    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  const links = (root: HTMLElement) => [...root.querySelectorAll('nav a')].map((a) => a.textContent?.trim());

  it('shows the brand and no navigation when signed out', async () => {
    const root = await render();

    expect(root.querySelector('.brand')?.textContent).toContain('Ledgerline');
    expect(root.querySelector('nav')).toBeNull();
  });

  it('shows a trader the trade link', async () => {
    expect(links(await render(['trader']))).toEqual(['Portfolios', 'Trade', 'Alerts']);
  });

  it('hides the trade link from a viewer and an admin', async () => {
    expect(links(await render(['viewer']))).toEqual(['Portfolios', 'Alerts']);
    TestBed.inject(SessionStore).clear();
    expect(links(await render(['admin']))).toEqual(['Portfolios', 'Alerts']);
  });

  it('switches the language in place and offers the way back', async () => {
    const root = await render(['trader']);
    const toggle = () => root.querySelector<HTMLButtonElement>('app-language-toggle button')!;

    toggle().click();
    TestBed.tick();

    expect(links(root)).toEqual(['Portfele', 'Handel', 'Alerty']);
    expect(toggle().getAttribute('aria-label')).toBe('EN – switch to English');
    expect(toggle().lang).toBe('en');
  });

  it('streams prices only while signed in', async () => {
    await render();
    expect(open).not.toHaveBeenCalled();

    TestBed.inject(SessionStore).signIn(tokenResponse('t'));
    TestBed.tick();

    expect(open).toHaveBeenCalledExactlyOnceWith('t');
  });

  it('says in words that prices are live', async () => {
    open.mockReturnValue(concat(of({ kind: 'open' }), NEVER));

    expect((await render(['viewer'])).querySelector('app-connection-status')?.textContent).toContain('Prices: Live');
  });

  it('shows the signed-in email', async () => {
    expect((await render(['viewer'])).querySelector('.email')?.textContent).toContain('trader@demo.ledgerline.dev');
  });
});
