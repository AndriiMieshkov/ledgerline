import { Component } from '@angular/core';
import { fetchPage } from './fetch-page';

@Component({ template: '' })
class Page {}

describe('fetchPage', () => {
  const list = vi.fn(async () => Page);
  const detail = vi.fn(async () => Page);
  const other = vi.fn(async () => Page);
  const routes = [
    { path: '', pathMatch: 'full' as const, redirectTo: 'portfolios' },
    { path: 'portfolios', loadComponent: list },
    { path: 'portfolios/:id', loadComponent: detail },
    { path: '**', loadComponent: other },
  ];

  beforeEach(() => vi.clearAllMocks());

  it.each([
    ['/portfolios', list],
    ['/portfolios/', list],
    ['/portfolios/42', detail],
  ])('loads the code of %s and nothing else', (path, expected) => {
    fetchPage(routes, path);

    for (const load of [list, detail, other]) {
      expect(load).toHaveBeenCalledTimes(load === expected ? 1 : 0);
    }
  });

  it('leaves redirects and unknown addresses to the router', () => {
    fetchPage(routes, '/');
    fetchPage(routes, '/portfolios/42/more');

    expect(list).not.toHaveBeenCalled();
    expect(detail).not.toHaveBeenCalled();
    expect(other).not.toHaveBeenCalled();
  });

  it('does not report a failed download; the router will', async () => {
    const failing = vi.fn(async () => Promise.reject(new Error('offline')));

    expect(() => fetchPage([{ path: 'x', loadComponent: failing }], '/x')).not.toThrow();
    await Promise.resolve();
    expect(failing).toHaveBeenCalledOnce();
  });
});
