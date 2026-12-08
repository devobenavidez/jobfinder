import { inject } from '@angular/core';
import { BlockedCompanyItem } from '@api/models/blocked-company-item';
import { HiddenGroupItem } from '@api/models/hidden-group-item';
import { SearchesService } from '@api/services/searches.service';
import { patchState, signalStore, withMethods, withState } from '@ngrx/signals';
import { firstValueFrom } from 'rxjs';
import { problemMessage } from './search-runs.store';

interface ExclusionsState {
  blocked: BlockedCompanyItem[];
  hidden: HiddenGroupItem[];
  saving: boolean;
  error: string | null;
}

const initialState: ExclusionsState = { blocked: [], hidden: [], saving: false, error: null };

/** Empresas bloqueadas (JOB-012) y ofertas ocultas (JOB-013), globales. Cliente generado (ADR-005). */
export const ExclusionsStore = signalStore(
  { providedIn: 'root' },
  withState(initialState),
  withMethods((store, api = inject(SearchesService)) => {
    async function attempt<T>(action: () => Promise<T>): Promise<T | null> {
      patchState(store, { saving: true, error: null });
      try {
        const result = await action();
        patchState(store, { saving: false });
        return result;
      } catch (error) {
        patchState(store, { saving: false, error: problemMessage(error) });
        return null;
      }
    }

    return {
      async load(): Promise<void> {
        await attempt(async () => {
          const [blocked, hidden] = await Promise.all([
            firstValueFrom(api.listBlockedCompanies()),
            firstValueFrom(api.listHiddenGroups()),
          ]);
          patchState(store, { blocked, hidden });
        });
      },
      /** Devuelve la empresa bloqueada, con cuántas postulaciones tiene (que no cambian). */
      block(company: string): Promise<BlockedCompanyItem | null> {
        return attempt(async () => {
          const item = await firstValueFrom(api.blockCompany({ body: { company } }));
          patchState(store, {
            blocked: [...store.blocked().filter((b) => b.id !== item.id), item],
          });
          return item;
        });
      },
      async unblock(id: string): Promise<boolean> {
        const done = await attempt(() => firstValueFrom(api.unblockCompany({ id })));
        if (done === null) return false;
        patchState(store, { blocked: store.blocked().filter((b) => b.id !== id) });
        return true;
      },
      hide(groupId: string, reason: string | null): Promise<HiddenGroupItem | null> {
        return attempt(async () => {
          const item = await firstValueFrom(api.hideGroup({ body: { groupId, reason } }));
          patchState(store, {
            hidden: [item, ...store.hidden().filter((h) => h.groupId !== groupId)],
          });
          return item;
        });
      },
      async unhide(groupId: string): Promise<boolean> {
        const done = await attempt(() => firstValueFrom(api.unhideGroup({ groupId })));
        if (done === null) return false;
        patchState(store, { hidden: store.hidden().filter((h) => h.groupId !== groupId) });
        return true;
      },
      clearError(): void {
        patchState(store, { error: null });
      },
    };
  }),
);
