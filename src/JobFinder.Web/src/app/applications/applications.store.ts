import { HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { ApplicationDetail } from '@api/models/application-detail';
import { ApplicationStatus } from '@api/models/application-status';
import { ApplicationSummary } from '@api/models/application-summary';
import { ManualApplicationRequest } from '@api/models/manual-application-request';
import { MarkAppliedRequest } from '@api/models/mark-applied-request';
import { UpdateApplicationRequest } from '@api/models/update-application-request';
import { ApplicationsService } from '@api/services/applications.service';
import { patchState, signalStore, withMethods, withState } from '@ngrx/signals';
import { firstValueFrom, Observable } from 'rxjs';

export type FieldErrors = Record<string, string[]>;

export interface ApplicationFilters {
  status: ApplicationStatus | null;
  profileId: string | null;
  stale: boolean;
  archived: boolean;
}

interface ApplicationsState {
  applications: ApplicationSummary[];
  filters: ApplicationFilters;
  current: ApplicationDetail | null;
  loading: boolean;
  saving: boolean;
  error: string | null;
  fieldErrors: FieldErrors | null;
}

const initialState: ApplicationsState = {
  applications: [],
  filters: { status: null, profileId: null, stale: false, archived: false },
  current: null,
  loading: false,
  saving: false,
  error: null,
  fieldErrors: null,
};

/** Postulaciones (JF-006). Usa el cliente generado (ADR-005). */
export const ApplicationsStore = signalStore(
  { providedIn: 'root' },
  withState(initialState),
  withMethods((store, api = inject(ApplicationsService)) => {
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

    /** Guarda y deja el detalle devuelto como actual; `null` si falló. */
    const save = async (call: Observable<ApplicationDetail>): Promise<ApplicationDetail | null> => {
      patchState(store, { saving: true, error: null, fieldErrors: null });
      try {
        const current = await firstValueFrom(call);
        patchState(store, { saving: false, current });
        return current;
      } catch (error) {
        return fail(error);
      }
    };

    const load = async (): Promise<void> => {
      const f = store.filters();
      patchState(store, { loading: true, error: null });
      try {
        const applications = await firstValueFrom(
          api.listApplications({
            status: f.status ?? undefined,
            profileId: f.profileId ?? undefined,
            stale: f.stale ? true : undefined,
            archived: f.archived,
          }),
        );
        patchState(store, { applications, loading: false });
      } catch (error) {
        fail(error);
      }
    };

    return {
      load,
      async setFilters(filters: Partial<ApplicationFilters>): Promise<void> {
        patchState(store, { filters: { ...store.filters(), ...filters } });
        await load();
      },
      async loadOne(id: string): Promise<void> {
        patchState(store, { loading: true, error: null, current: null });
        try {
          patchState(store, {
            current: await firstValueFrom(api.getApplication({ id })),
            loading: false,
          });
        } catch (error) {
          fail(error);
        }
      },
      clearErrors(): void {
        patchState(store, { error: null, fieldErrors: null });
      },
      createManual(body: ManualApplicationRequest): Promise<ApplicationDetail | null> {
        return save(api.createManualApplication({ body }));
      },
      /**
       * "Marcar como postulada" (APP-001). Si el grupo ya tenía postulación (409), devuelve esa:
       * una oferta se marca una sola vez.
       */
      async markApplied(body: MarkAppliedRequest): Promise<ApplicationDetail | null> {
        patchState(store, { saving: true, error: null, fieldErrors: null });
        try {
          const created = await firstValueFrom(api.markApplied({ body }));
          patchState(store, { saving: false });
          return created;
        } catch (error) {
          const existing = existingApplication(error);
          if (existing) {
            try {
              const found = await firstValueFrom(api.getApplication({ id: existing }));
              patchState(store, { saving: false });
              return found;
            } catch (inner) {
              return fail(inner);
            }
          }
          return fail(error);
        }
      },
      changeStatus(id: string, status: ApplicationStatus, note: string | null) {
        return save(api.changeApplicationStatus({ id, body: { status, note } }));
      },
      addNote(id: string, note: string) {
        return save(api.addApplicationNote({ id, body: { note } }));
      },
      reopen(id: string) {
        return save(api.reopenApplication({ id }));
      },
      update(id: string, body: UpdateApplicationRequest) {
        return save(api.updateApplication({ id, body }));
      },
      setArchived(id: string, archived: boolean) {
        return save(archived ? api.archiveApplication({ id }) : api.unarchiveApplication({ id }));
      },
      /** Elimina para siempre (APP-006); la página pide confirmación antes. */
      async remove(id: string): Promise<boolean> {
        patchState(store, { saving: true, error: null });
        try {
          await firstValueFrom(api.deleteApplication({ id }));
          patchState(store, { saving: false, current: null });
          return true;
        } catch (error) {
          fail(error);
          return false;
        }
      },
    };
  }),
);

function existingApplication(error: unknown): string | null {
  if (error instanceof HttpErrorResponse && error.status === 409) {
    return (error.error as { applicationId?: string } | null)?.applicationId ?? null;
  }
  return null;
}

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
