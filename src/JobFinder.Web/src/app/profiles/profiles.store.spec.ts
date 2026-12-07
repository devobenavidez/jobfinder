import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ProfilesService } from '@api/services/profiles.service';
import { SourcesService } from '@api/services/sources.service';
import { of, throwError } from 'rxjs';
import { ProfilesStore } from './profiles.store';

function setup(profiles: Partial<ProfilesService>) {
  TestBed.configureTestingModule({
    providers: [
      { provide: ProfilesService, useValue: profiles },
      { provide: SourcesService, useValue: { listSources: () => of([]) } },
    ],
  });
  return TestBed.inject(ProfilesStore);
}

describe('ProfilesStore', () => {
  it('PRF_008_keeps_api_field_errors_for_the_wizard', async () => {
    const problem = {
      type: 'urn:selrole:problem:profile-invalid',
      errors: { residenceCountry: ['"XX" no es un código'] },
    };
    const store = setup({
      createProfile: () => throwError(() => new HttpErrorResponse({ status: 400, error: problem })),
    });

    const created = await store.create({ name: 'x', keywords: ['x'], residenceCountry: 'XX' });

    expect(created).toBeNull();
    expect(store.fieldErrors()).toEqual(problem.errors);
    expect(store.error()).toBeNull();
  });

  it('PRF_005_reports_name_conflict_when_unarchiving', async () => {
    const detail =
      'Ya hay un perfil activo llamado ".NET". Elige otro nombre o archiva el otro perfil.';
    const store = setup({
      unarchiveProfile: () =>
        throwError(() => new HttpErrorResponse({ status: 409, error: { detail } })),
      listProfiles: () => of([]),
    });

    const ok = await store.setArchived('p1', false);

    expect(ok).toBe(false);
    expect(store.error()).toBe(detail);
  });

  it('PRF_005_reloads_with_archived_when_asked', async () => {
    const calls: unknown[] = [];
    const store = setup({ listProfiles: (params) => (calls.push(params), of([])) });

    await store.setIncludeArchived(true);

    expect(calls).toEqual([{ includeArchived: true }]);
  });

  it('PRF_002_loads_the_catalog_from_the_api_once', async () => {
    let calls = 0;
    const catalog = { countries: ['CO'], regions: ['LATAM'] };
    const store = setup({ getProfileCatalog: () => (calls++, of(catalog)) });

    await store.loadCatalog();
    await store.loadCatalog();

    expect(store.catalog()).toEqual(catalog);
    expect(calls).toBe(1);
  });
});
