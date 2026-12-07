import { HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { ProfileCatalog } from '@api/models/profile-catalog';
import { ProfileDefinition } from '@api/models/profile-definition';
import { ProfileDetail } from '@api/models/profile-detail';
import { ProfileSummary } from '@api/models/profile-summary';
import { ProfileVersionItem } from '@api/models/profile-version-item';
import { SourceInfo } from '@api/models/source-info';
import { UpdateProfileResponse } from '@api/models/update-profile-response';
import { ProfilesService } from '@api/services/profiles.service';
import { SourcesService } from '@api/services/sources.service';
import { patchState, signalStore, withMethods, withState } from '@ngrx/signals';
import { firstValueFrom } from 'rxjs';

export type FieldErrors = Record<string, string[]>;

interface ProfilesState {
  profiles: ProfileSummary[];
  includeArchived: boolean;
  sources: SourceInfo[];
  /** Países y regiones que acepta la API (PRF-002). */
  catalog: ProfileCatalog | null;
  loading: boolean;
  saving: boolean;
  /** Error general (no encontrado, nombre repetido, API caída…). */
  error: string | null;
  /** Errores de validación de la API por campo (PRF-001, PRF-002, PRF-008). */
  fieldErrors: FieldErrors | null;
}

const initialState: ProfilesState = {
  profiles: [],
  includeArchived: false,
  sources: [],
  catalog: null,
  loading: false,
  saving: false,
  error: null,
  fieldErrors: null,
};

/** Perfiles de búsqueda (JF-004). Usa el cliente generado (ADR-005); nunca HttpClient directo. */
export const ProfilesStore = signalStore(
  { providedIn: 'root' },
  withState(initialState),
  withMethods((store, api = inject(ProfilesService), sourcesApi = inject(SourcesService)) => {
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

    const loadProfiles = async (): Promise<void> => {
      patchState(store, { loading: true, error: null });
      try {
        const profiles = await firstValueFrom(
          api.listProfiles({ includeArchived: store.includeArchived() }),
        );
        patchState(store, { profiles, loading: false });
      } catch (error) {
        fail(error);
      }
    };

    return {
      loadProfiles,
      async setIncludeArchived(includeArchived: boolean): Promise<void> {
        patchState(store, { includeArchived });
        await loadProfiles();
      },
      async loadSources(): Promise<void> {
        if (store.sources().length > 0) return;
        try {
          patchState(store, { sources: await firstValueFrom(sourcesApi.listSources()) });
        } catch (error) {
          fail(error);
        }
      },
      async loadCatalog(): Promise<void> {
        if (store.catalog()) return;
        try {
          patchState(store, { catalog: await firstValueFrom(api.getProfileCatalog()) });
        } catch (error) {
          fail(error);
        }
      },
      clearErrors(): void {
        patchState(store, { error: null, fieldErrors: null });
      },
      async getProfile(id: string): Promise<ProfileDetail | null> {
        patchState(store, { error: null });
        try {
          return await firstValueFrom(api.getProfile({ id }));
        } catch (error) {
          return fail(error);
        }
      },
      async getVersions(id: string): Promise<ProfileVersionItem[]> {
        try {
          return await firstValueFrom(api.listProfileVersions({ id }));
        } catch (error) {
          fail(error);
          return [];
        }
      },
      async create(definition: ProfileDefinition): Promise<ProfileDetail | null> {
        patchState(store, { saving: true, error: null, fieldErrors: null });
        try {
          const created = await firstValueFrom(api.createProfile({ body: definition }));
          patchState(store, { saving: false });
          return created;
        } catch (error) {
          return fail(error);
        }
      },
      async update(
        id: string,
        definition: ProfileDefinition,
      ): Promise<UpdateProfileResponse | null> {
        patchState(store, { saving: true, error: null, fieldErrors: null });
        try {
          const updated = await firstValueFrom(api.updateProfile({ id, body: definition }));
          patchState(store, { saving: false });
          return updated;
        } catch (error) {
          return fail(error);
        }
      },
      /** Archiva o desarchiva y recarga la lista; un nombre repetido queda en `error` (PRF-005). */
      async setArchived(id: string, archived: boolean): Promise<boolean> {
        patchState(store, { error: null });
        try {
          await firstValueFrom(
            archived ? api.archiveProfile({ id }) : api.unarchiveProfile({ id }),
          );
          await loadProfiles();
          return true;
        } catch (error) {
          fail(error);
          return false;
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
