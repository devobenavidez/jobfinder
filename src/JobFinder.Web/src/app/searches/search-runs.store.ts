import { HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { RunApplication } from '@api/models/run-application';
import { RunDetail } from '@api/models/run-detail';
import { RunSummary } from '@api/models/run-summary';
import { SearchesService } from '@api/services/searches.service';
import { patchState, signalStore, withMethods, withState } from '@ngrx/signals';
import { firstValueFrom } from 'rxjs';

interface SearchRunsState {
  /** Ejecuciones del perfil cargado, la más reciente primero. */
  runs: RunSummary[];
  current: RunDetail | null;
  running: boolean;
  loading: boolean;
  error: string | null;
}

const initialState: SearchRunsState = {
  runs: [],
  current: null,
  running: false,
  loading: false,
  error: null,
};

/** Búsquedas de un perfil (JF-005). Usa el cliente generado (ADR-005). */
export const SearchRunsStore = signalStore(
  { providedIn: 'root' },
  withState(initialState),
  withMethods((store, api = inject(SearchesService)) => ({
    /** Corre la búsqueda con la versión vigente (JOB-001); `null` si falló (el motivo queda en `error`). */
    async run(profileId: string): Promise<RunDetail | null> {
      patchState(store, { running: true, error: null });
      try {
        const current = await firstValueFrom(api.runSearch({ id: profileId }));
        patchState(store, { running: false, current });
        return current;
      } catch (error) {
        patchState(store, { running: false, error: problemMessage(error) });
        return null;
      }
    },
    async loadRuns(profileId: string): Promise<void> {
      patchState(store, { runs: [] });
      try {
        patchState(store, { runs: await firstValueFrom(api.listSearchRuns({ id: profileId })) });
      } catch (error) {
        patchState(store, { error: problemMessage(error) });
      }
    },
    /** La tarjeta del grupo queda "Postulada" sin recargar la ejecución (APP-008). */
    setApplication(groupId: string, application: RunApplication): void {
      const current = store.current();
      if (!current) return;
      patchState(store, {
        current: {
          ...current,
          results: current.results.map((r) => (r.groupId === groupId ? { ...r, application } : r)),
        },
      });
    },
    /** Vuelve a leer la ejecución abierta (marcas de JOB-014 tras ocultar o bloquear). */
    async refreshRun(): Promise<void> {
      const current = store.current();
      if (!current) return;
      try {
        patchState(store, {
          current: await firstValueFrom(api.getSearchRun({ runId: current.run.id })),
        });
      } catch (error) {
        patchState(store, { error: problemMessage(error) });
      }
    },
    async loadRun(runId: string): Promise<void> {
      if (store.current()?.run.id === runId) return;
      patchState(store, { loading: true, error: null, current: null });
      try {
        patchState(store, {
          current: await firstValueFrom(api.getSearchRun({ runId })),
          loading: false,
        });
      } catch (error) {
        patchState(store, { loading: false, error: problemMessage(error) });
      }
    },
  })),
);

export function problemMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) return 'No se pudo contactar la API.';
    const problem = error.error as { title?: string; detail?: string } | null;
    return problem?.detail ?? problem?.title ?? `La API respondió ${error.status}.`;
  }
  return 'Ocurrió un error inesperado.';
}
