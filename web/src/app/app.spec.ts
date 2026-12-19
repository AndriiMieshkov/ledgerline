import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { SessionStore } from './core/auth/session.store';
import { tokenResponse } from './core/auth/testing';

describe('App shell', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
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
    expect(links(await render(['trader']))).toEqual(['Portfolios', 'Trade']);
  });

  it('hides the trade link from a viewer and an admin', async () => {
    expect(links(await render(['viewer']))).toEqual(['Portfolios']);
    TestBed.inject(SessionStore).clear();
    expect(links(await render(['admin']))).toEqual(['Portfolios']);
  });

  it('shows the signed-in email', async () => {
    expect((await render(['viewer'])).querySelector('.email')?.textContent).toContain('trader@demo.ledgerline.dev');
  });
});
