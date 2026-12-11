import { DestroyRef, Injectable, effect, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AnalysesStore } from './analyses.store';

const PollingIntervalMs = 3000;

/**
 * Polling adaptativo de análisis pendientes (AGT-UI-polling).
 *
 * - Corre cada 3 s **sólo** mientras `AnalysesStore.hasPending()` es `true` y la pestaña está
 *   visible (`document.visibilityState === 'visible'`).
 * - Con `visibilitychange` se pausa en background y dispara un refresco inmediato al volver al
 *   foreground: cubre "dejé Selrole abierto y el agente tardó X minutos".
 * - Se apaga solo cuando `hasPending()` vuelve a `false`.
 */
@Injectable({ providedIn: 'root' })
export class AnalysisPollingService {
  private readonly store = inject(AnalysesStore);
  private readonly destroyRef = inject(DestroyRef);
  private timer: ReturnType<typeof setInterval> | null = null;
  private visibilityHandler: (() => void) | null = null;

  constructor() {
    // Reacciona al signal de pendientes: cambia timer según corresponda.
    effect(() => {
      const hasPending = this.store.hasPending();
      if (hasPending && this.isVisible()) {
        this.ensureTimer();
      } else {
        this.stopTimer();
      }
    });

    this.visibilityHandler = (): void => {
      if (!this.store.hasPending()) return;
      if (this.isVisible()) {
        // Al volver a foreground: poll inmediato y reanuda timer.
        void this.store.refreshPending();
        this.ensureTimer();
      } else {
        this.stopTimer();
      }
    };
    document.addEventListener('visibilitychange', this.visibilityHandler);
    this.destroyRef.onDestroy(() => {
      this.stopTimer();
      if (this.visibilityHandler) {
        document.removeEventListener('visibilitychange', this.visibilityHandler);
        this.visibilityHandler = null;
      }
    });

    takeUntilDestroyed(this.destroyRef);
  }

  /** `true` en navegadores; en jsdom (vitest) el default es 'visible' también. */
  private isVisible(): boolean {
    return typeof document === 'undefined' || document.visibilityState === 'visible';
  }

  private ensureTimer(): void {
    if (this.timer !== null) return;
    this.timer = setInterval(() => {
      void this.store.refreshPending();
    }, PollingIntervalMs);
  }

  private stopTimer(): void {
    if (this.timer !== null) {
      clearInterval(this.timer);
      this.timer = null;
    }
  }
}
