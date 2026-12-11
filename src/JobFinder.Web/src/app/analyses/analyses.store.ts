import { HttpErrorResponse } from '@angular/common/http';
import { computed, inject } from '@angular/core';
import { AgentAnalysisDetail } from '@api/models/agent-analysis-detail';
import { AgentAnalysisStatus } from '@api/models/agent-analysis-status';
import { AgentAnalysisSummary } from '@api/models/agent-analysis-summary';
import { AnalysesService } from '@api/services/analyses.service';
import { patchState, signalStore, withComputed, withMethods, withState } from '@ngrx/signals';
import { firstValueFrom } from 'rxjs';

export type FieldErrors = Record<string, string[]>;

interface AnalysesState {
  /** Todos los análisis conocidos, indexados por id. Cada grupo puede tener varias combinaciones (perfil × plantilla). */
  byId: Record<string, AgentAnalysisSummary>;
  /** Detalle completo del análisis actualmente "abierto" en el panel. */
  current: AgentAnalysisDetail | null;
  loading: boolean;
  saving: boolean;
  error: string | null;
  fieldErrors: FieldErrors | null;
}

const initialState: AnalysesState = {
  byId: {},
  current: null,
  loading: false,
  saving: false,
  error: null,
  fieldErrors: null,
};

/** Puente al agente (JF-007). Usa el cliente generado. */
export const AnalysesStore = signalStore(
  { providedIn: 'root' },
  withState(initialState),
  withComputed((store) => ({
    all: computed(() => Object.values(store.byId())),
    pendingIds: computed(() =>
      Object.values(store.byId())
        .filter((a) => a.status === ('Pending' satisfies AgentAnalysisStatus))
        .map((a) => a.id),
    ),
    hasPending: computed(() =>
      Object.values(store.byId()).some(
        (a) => a.status === ('Pending' satisfies AgentAnalysisStatus),
      ),
    ),
  })),
  withComputed((store) => ({
    /** Análisis del grupo ordenados del más reciente al más viejo. */
    forGroup: computed(
      () =>
        (groupId: string): AgentAnalysisSummary[] =>
          store
            .all()
            .filter((a) => a.groupId === groupId)
            .sort((a, b) => Date.parse(b.requestedAt) - Date.parse(a.requestedAt)),
    ),
    /** El último análisis conocido del grupo (el que la tarjeta muestra). */
    latestForGroup: computed(() => (groupId: string): AgentAnalysisSummary | null => {
      const all = store.all().filter((a) => a.groupId === groupId);
      return all.length === 0
        ? null
        : all.reduce((latest, a) =>
            Date.parse(a.requestedAt) > Date.parse(latest.requestedAt) ? a : latest,
          );
    }),
  })),
  withMethods((store, api = inject(AnalysesService)) => {
    const merge = (summaries: AgentAnalysisSummary[]): void => {
      const next = { ...store.byId() };
      for (const s of summaries) {
        next[s.id] = s;
      }
      patchState(store, { byId: next });
    };

    const fail = (error: unknown): null => {
      const fieldErrors = validationErrors(error);
      patchState(store, {
        saving: false,
        loading: false,
        fieldErrors,
        error: fieldErrors ? null : problemMessage(error),
      });
      return null;
    };

    const refreshForGroup = async (groupId: string): Promise<void> => {
      patchState(store, { loading: true, error: null });
      try {
        const list = await firstValueFrom(api.listAnalyses({ groupId }));
        // Removemos los análisis previos de ese grupo y reemplazamos con lo que devolvió la API
        // (para reflejar borrados remotos).
        const next: Record<string, AgentAnalysisSummary> = {};
        for (const [id, s] of Object.entries(store.byId())) {
          if (s.groupId !== groupId) next[id] = s;
        }
        for (const s of list) next[s.id] = s;
        patchState(store, { byId: next, loading: false });
      } catch (error) {
        fail(error);
      }
    };

    const refreshById = async (id: string): Promise<AgentAnalysisSummary | null> => {
      try {
        const detail = await firstValueFrom(api.getAnalysis({ id }));
        merge([detail.summary]);
        return detail.summary;
      } catch (error) {
        return fail(error);
      }
    };

    return {
      refreshForGroup,
      refreshById,

      /** Refresca por id (silencioso) los pendientes; lo usa el polling. */
      async refreshPending(): Promise<void> {
        const ids = store.pendingIds();
        await Promise.all(ids.map((id) => refreshById(id)));
      },

      clearErrors(): void {
        patchState(store, { error: null, fieldErrors: null });
      },

      /** Abre el panel con el detalle del análisis. */
      async open(id: string): Promise<void> {
        patchState(store, { loading: true, current: null, error: null });
        try {
          const detail = await firstValueFrom(api.getAnalysis({ id }));
          merge([detail.summary]);
          patchState(store, { current: detail, loading: false });
        } catch (error) {
          fail(error);
        }
      },

      close(): void {
        patchState(store, { current: null, error: null, fieldErrors: null });
      },

      /** Pide un análisis nuevo (AGT-005: si existe, devuelve el existente). */
      async request(groupId: string, profileId: string): Promise<AgentAnalysisSummary | null> {
        patchState(store, { saving: true, error: null, fieldErrors: null });
        try {
          const created = await firstValueFrom(
            api.createAnalysis({ body: { groupId, profileId } }),
          );
          merge([created]);
          patchState(store, { saving: false });
          return created;
        } catch (error) {
          return fail(error);
        }
      },

      /** Cancelar/borrar el análisis (AGT-009); confirmar en la UI antes de llamar. */
      async cancel(id: string): Promise<boolean> {
        patchState(store, { saving: true, error: null });
        try {
          await firstValueFrom(api.cancelAnalysis({ id }));
          const next = { ...store.byId() };
          delete next[id];
          patchState(store, { byId: next, saving: false, current: null });
          return true;
        } catch (error) {
          fail(error);
          return false;
        }
      },

      /** Re-analizar (AGT-005): borra el previo y arranca un pendiente nuevo. */
      async reanalyze(id: string): Promise<AgentAnalysisSummary | null> {
        patchState(store, { saving: true, error: null });
        try {
          const created = await firstValueFrom(api.reanalyzeAnalysis({ id }));
          const next = { ...store.byId() };
          delete next[id];
          next[created.id] = created;
          patchState(store, { byId: next, saving: false });
          return created;
        } catch (error) {
          return fail(error);
        }
      },

      /** Pegar JSON del agente a mano (AGT-011). Devuelve el detalle o null si no pasó. */
      async paste(id: string, json: string): Promise<AgentAnalysisDetail | null> {
        patchState(store, { saving: true, error: null, fieldErrors: null });
        try {
          const detail = await firstValueFrom(api.pasteAnalysisResult({ id, body: { json } }));
          merge([detail.summary]);
          patchState(store, { current: detail, saving: false });
          return detail;
        } catch (error) {
          return fail(error);
        }
      },
    };
  }),
);

function validationErrors(error: unknown): FieldErrors | null {
  if (error instanceof HttpErrorResponse && error.status === 400) {
    const errors = (error.error as { errors?: FieldErrors } | null)?.errors;
    return errors && Object.keys(errors).length > 0 ? errors : null;
  }
  return null;
}

function problemMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) return 'No se pudo contactar la API.';
    const problem = error.error as { title?: string; detail?: string } | null;
    return problem?.detail ?? problem?.title ?? `La API respondió ${error.status}.`;
  }
  return 'Ocurrió un error inesperado.';
}
