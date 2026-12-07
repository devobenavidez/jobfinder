import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { THEME_STORAGE_KEY, ThemeStore } from './theme.store';

function fakeDocument(options: {
  saved?: string | null;
  prefersDark?: boolean;
  storageThrows?: boolean;
}) {
  const stored = new Map<string, string>();
  if (options.saved) {
    stored.set(THEME_STORAGE_KEY, options.saved);
  }
  const storage = {
    getItem: (key: string) => {
      if (options.storageThrows) throw new Error('bloqueado');
      return stored.get(key) ?? null;
    },
    setItem: (key: string, value: string) => {
      if (options.storageThrows) throw new Error('bloqueado');
      stored.set(key, value);
    },
  };
  const documentElement = { dataset: {} as Record<string, string> };
  const doc = {
    documentElement,
    defaultView: {
      localStorage: storage,
      matchMedia: () => ({ matches: options.prefersDark ?? false }),
    },
  };
  return { doc, stored, documentElement };
}

function create(options: Parameters<typeof fakeDocument>[0]) {
  const fake = fakeDocument(options);
  TestBed.configureTestingModule({ providers: [{ provide: DOCUMENT, useValue: fake.doc }] });
  return { store: TestBed.inject(ThemeStore), ...fake };
}

describe('ThemeStore', () => {
  it('uses the saved mode and applies it to <html>', () => {
    const { store, documentElement } = create({ saved: 'dark', prefersDark: false });

    expect(store.mode()).toBe('dark');
    expect(documentElement.dataset['theme']).toBe('dark');
  });

  it('follows the system preference when nothing is saved', () => {
    const { store } = create({ prefersDark: true });

    expect(store.mode()).toBe('dark');
  });

  it('toggles, applies and remembers the mode', () => {
    const { store, stored, documentElement } = create({ saved: 'light' });

    store.toggle();

    expect(store.mode()).toBe('dark');
    expect(documentElement.dataset['theme']).toBe('dark');
    expect(stored.get(THEME_STORAGE_KEY)).toBe('dark');
  });

  it('still works when the browser blocks storage', () => {
    const { store, documentElement } = create({ storageThrows: true, prefersDark: false });

    store.toggle();

    expect(store.mode()).toBe('dark');
    expect(documentElement.dataset['theme']).toBe('dark');
  });
});
