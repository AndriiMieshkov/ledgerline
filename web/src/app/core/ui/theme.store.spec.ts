import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { ThemeStore } from './theme.store';

describe('ThemeStore', () => {
  let systemChanged: (event: { matches: boolean }) => void;
  let root: { dataset: Record<string, string> };

  function create(systemDark: boolean): ThemeStore {
    root = { dataset: {} };
    const matchMedia = () => ({
      matches: systemDark,
      addEventListener: (_: string, listener: typeof systemChanged) => (systemChanged = listener),
    });
    TestBed.configureTestingModule({
      providers: [{ provide: DOCUMENT, useValue: { documentElement: root, defaultView: { matchMedia } } }],
    });
    return TestBed.inject(ThemeStore);
  }

  it('follows the system, including later changes, without marking the page', () => {
    const store = create(true);
    expect(store.theme()).toBe('dark');

    systemChanged({ matches: false });

    expect(store.theme()).toBe('light');
    expect(root.dataset).toEqual({});
  });

  it('lets the choice of the user win over the system', () => {
    const store = create(true);

    store.toggle();
    systemChanged({ matches: true });

    expect(store.theme()).toBe('light');
    expect(root.dataset['theme']).toBe('light');

    store.toggle();
    expect(root.dataset['theme']).toBe('dark');
  });
});
