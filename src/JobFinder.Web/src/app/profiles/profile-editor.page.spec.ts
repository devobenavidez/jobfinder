import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter, Router } from '@angular/router';
import { ProfileDefinition } from '@api/models/profile-definition';
import { ProfileDetail } from '@api/models/profile-detail';
import { ProfilesService } from '@api/services/profiles.service';
import { SourcesService } from '@api/services/sources.service';
import { of } from 'rxjs';
import { ProfileEditorPage } from './profile-editor.page';
import { ProfileWizard } from './profile-wizard';

const original: ProfileDetail = {
  id: 'p1',
  currentVersion: 3,
  createdAt: '2026-12-01T00:00:00Z',
  updatedAt: '2026-12-05T00:00:00Z',
  archivedAt: null,
  definition: {
    schemaVersion: 1,
    name: '.NET backend remoto',
    keywords: ['.net'],
    residenceCountry: 'CO',
    staleAfterDays: 21,
  },
};

async function render(inputs: { id?: string; from?: string }) {
  const created: ProfileDefinition[] = [];
  const updated: { id: string; body: ProfileDefinition }[] = [];
  const profiles: Partial<ProfilesService> = {
    getProfileCatalog: () => of({ countries: ['CO'], regions: ['LATAM'] }),
    getProfile: ({ id }) => of({ ...original, id }),
    createProfile: ({ body }) => (
      created.push(body),
      of({ ...original, id: 'p2', currentVersion: 1, definition: body })
    ),
    updateProfile: ({ id, body }) => (
      updated.push({ id, body }),
      of({ profile: { ...original, currentVersion: 4, definition: body }, versionCreated: true })
    ),
  };
  TestBed.configureTestingModule({
    imports: [ProfileEditorPage],
    providers: [
      provideRouter([]),
      { provide: ProfilesService, useValue: profiles },
      { provide: SourcesService, useValue: { listSources: () => of([]) } },
    ],
  });
  const router = TestBed.inject(Router);
  const navigated: string[] = [];
  router.navigateByUrl = (url) => (navigated.push(String(url)), Promise.resolve(true));
  const fixture = TestBed.createComponent(ProfileEditorPage);
  if (inputs.id) fixture.componentRef.setInput('id', inputs.id);
  if (inputs.from) fixture.componentRef.setInput('from', inputs.from);
  await fixture.whenStable();
  await fixture.whenStable();
  const wizard = () =>
    fixture.debugElement.query(By.directive(ProfileWizard)).componentInstance as ProfileWizard;
  return { fixture, wizard, created, updated, navigated };
}

describe('ProfileEditorPage', () => {
  it('PRF_006_duplicate_prefills_current_version_and_creates_version_1', async () => {
    const { fixture, wizard, created, updated, navigated } = await render({ from: 'p1' });

    expect(wizard().initial()?.name).toBe('.NET backend remoto (copia)');
    expect(wizard().initial()?.keywords).toEqual(['.net']);

    wizard().submit();
    await fixture.whenStable();

    expect(updated).toEqual([]);
    expect(created).toHaveLength(1);
    expect(created[0].name).toBe('.NET backend remoto (copia)');
    expect(navigated).toEqual(['/profiles/p2']);
  });

  it('edits the current version with an update', async () => {
    const { fixture, wizard, created, updated } = await render({ id: 'p1' });

    expect(wizard().initial()?.name).toBe('.NET backend remoto');
    wizard().submit();
    await fixture.whenStable();

    expect(created).toEqual([]);
    expect(updated.map((u) => u.id)).toEqual(['p1']);
  });

  it('starts a new profile empty', async () => {
    const { wizard } = await render({});

    expect(wizard().initial()).toBeNull();
  });
});
