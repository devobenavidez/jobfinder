import { HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { patchState, signalStore, withHooks, withMethods, withState } from '@ngrx/signals';
import { firstValueFrom } from 'rxjs';
import { HealthResponse } from '../api/generated/models/health-response';
import { HealthService } from '../api/generated/services/health.service';

interface HealthStoreState {
  health: HealthResponse | null;
  loading: boolean;
  error: string | null;
}

const initialState: HealthStoreState = { health: null, loading: false, error: null };

/** Estado de salud de la API. Usa el cliente generado (ADR-005); nunca HttpClient directo. */
export const HealthStore = signalStore(
  { providedIn: 'root' },
  withState(initialState),
  withMethods((store, api = inject(HealthService)) => ({
    async load(): Promise<void> {
      patchState(store, { loading: true, error: null });
      try {
        const health = await firstValueFrom(api.getHealth());
        patchState(store, { health, loading: false });
      } catch (error) {
        // 503 trae el mismo cuerpo que 200: la API responde, pero alguna dependencia no.
        const body =
          error instanceof HttpErrorResponse ? (error.error as HealthResponse | null) : null;
        patchState(store, {
          health: body?.status ? body : null,
          loading: false,
          error: body?.status ? null : 'No se pudo contactar la API',
        });
      }
    },
  })),
  withHooks({
    onInit(store) {
      void store.load();
    },
  }),
);
