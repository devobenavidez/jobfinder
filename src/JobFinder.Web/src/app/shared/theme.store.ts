import { DOCUMENT } from '@angular/common';
import { inject } from '@angular/core';
import { patchState, signalStore, withHooks, withMethods, withState } from '@ngrx/signals';

export type ThemeMode = 'light' | 'dark';

/** Clave en localStorage; la misma que lee el script de index.html para evitar el parpadeo. */
export const THEME_STORAGE_KEY = 'selrole-theme';

interface ThemeState {
  mode: ThemeMode;
}

/**
 * Modo claro u oscuro de Selrole. Se aplica como `data-theme` en `<html>` (styles.css y
 * material-theme.scss cambian sus tokens con ese atributo) y se recuerda en el navegador. Sin
 * preferencia guardada, sigue la del sistema. localStorage puede fallar (modo privado, bloqueado):
 * entonces el modo funciona igual, solo que no se recuerda.
 */
export const ThemeStore = signalStore(
  { providedIn: 'root' },
  withState<ThemeState>({ mode: 'light' }),
  withMethods((store, document = inject(DOCUMENT)) => {
    const apply = (mode: ThemeMode): void => {
      document.documentElement.dataset['theme'] = mode;
      patchState(store, { mode });
    };
    return {
      apply,
      toggle(): void {
        const mode: ThemeMode = store.mode() === 'dark' ? 'light' : 'dark';
        apply(mode);
        try {
          document.defaultView?.localStorage.setItem(THEME_STORAGE_KEY, mode);
        } catch {
          // Sin almacenamiento: el modo queda solo para esta sesión.
        }
      },
    };
  }),
  withHooks({
    onInit(store, document = inject(DOCUMENT)) {
      store.apply(initialMode(document));
    },
  }),
);

function initialMode(document: Document): ThemeMode {
  const window = document.defaultView;
  try {
    const saved = window?.localStorage.getItem(THEME_STORAGE_KEY);
    if (saved === 'light' || saved === 'dark') {
      return saved;
    }
  } catch {
    // Sin almacenamiento: se usa la preferencia del sistema.
  }
  return window?.matchMedia?.('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
}
