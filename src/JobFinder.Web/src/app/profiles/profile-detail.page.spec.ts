import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { ProfileDetail } from '@api/models/profile-detail';
import { ProfileVersionItem } from '@api/models/profile-version-item';
import { ProfilesService } from '@api/services/profiles.service';
import { SearchesService } from '@api/services/searches.service';
import { SourcesService } from '@api/services/sources.service';
import { detail as runDetail, summary } from '../searches/search-test-data';
import { of } from 'rxjs';
import { ProfileDetailPage } from './profile-detail.page';

const v1 = {
  schemaVersion: 1,
  name: 'Angular',
  keywords: ['angular'],
  residenceCountry: 'CO',
  staleAfterDays: 21,
};
const v2 = { ...v1, keywords: ['angular', 'rxjs'], staleAfterDays: 30 };
const detail: ProfileDetail = {
  id: 'p1',
  currentVersion: 2,
  createdAt: '2026-12-01T10:00:00Z',
  updatedAt: '2026-12-03T10:00:00Z',
  archivedAt: null,
  definition: v2,
};
const versions: ProfileVersionItem[] = [
  {
    number: 1,
    schemaVersion: 1,
    createdAt: '2026-12-01T10:00:00Z',
    changedFields: [],
    definition: v1,
  },
  {
    number: 2,
    schemaVersion: 1,
    createdAt: '2026-12-03T10:00:00Z',
    changedFields: ['keywords', 'staleAfterDays'],
    definition: v2,
  },
];

describe('ProfileDetailPage', () => {
  it('PRF_007_shows_versions_newest_first_with_changed_fields', async () => {
    TestBed.configureTestingModule({
      imports: [ProfileDetailPage],
      providers: [
        provideRouter([]),
        {
          provide: ProfilesService,
          useValue: { getProfile: () => of(detail), listProfileVersions: () => of(versions) },
        },
        { provide: SourcesService, useValue: { listSources: () => of([]) } },
        { provide: SearchesService, useValue: { listSearchRuns: () => of([]) } },
      ],
    });
    const fixture = TestBed.createComponent(ProfileDetailPage);
    fixture.componentRef.setInput('id', 'p1');
    await fixture.whenStable();
    await fixture.whenStable();

    const element: HTMLElement = fixture.nativeElement;
    const items = [...element.querySelectorAll('[data-testid="version-item"]')].map(
      (e) => e.textContent ?? '',
    );
    expect(items).toHaveLength(2);
    expect(items[0]).toContain('Versión 2');
    expect(items[0]).toContain('Palabras clave, Días para "sin respuesta"');
    expect(items[1]).toContain('Versión 1');
    expect(items[1]).toContain('Versión inicial');
    expect(element.querySelector('[data-testid="detail-current"]')?.textContent).toContain(
      'angular, rxjs',
    );
    expect(element.querySelector('[data-testid="duplicate"]')?.getAttribute('href')).toBe(
      '/profiles/new?from=p1',
    );
  });

  it('JOB_001_search_button_runs_and_opens_results', async () => {
    const runSearch = vi.fn(() => of(runDetail()));
    TestBed.configureTestingModule({
      imports: [ProfileDetailPage],
      providers: [
        provideRouter([]),
        {
          provide: ProfilesService,
          useValue: { getProfile: () => of(detail), listProfileVersions: () => of(versions) },
        },
        { provide: SourcesService, useValue: { listSources: () => of([]) } },
        {
          provide: SearchesService,
          useValue: { runSearch, listSearchRuns: () => of([summary({ id: 'r1' })]) },
        },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(ProfileDetailPage);
    fixture.componentRef.setInput('id', 'p1');
    await fixture.whenStable();
    await fixture.whenStable();
    fixture.detectChanges();
    const element: HTMLElement = fixture.nativeElement;
    expect(element.querySelector('[data-testid="latest-run"]')?.getAttribute('href')).toBe(
      '/profiles/p1/runs/r1',
    );

    element.querySelector<HTMLButtonElement>('[data-testid="search"]')!.click();
    await fixture.whenStable();

    expect(runSearch).toHaveBeenCalledWith({ id: 'p1' });
    expect(navigate).toHaveBeenCalledWith(['/profiles', 'p1', 'runs', 'r2']);
  });

  it('JOB_001_archived_profile_has_no_search_button', async () => {
    TestBed.configureTestingModule({
      imports: [ProfileDetailPage],
      providers: [
        provideRouter([]),
        {
          provide: ProfilesService,
          useValue: {
            getProfile: () => of({ ...detail, archivedAt: '2026-12-04T10:00:00Z' }),
            listProfileVersions: () => of(versions),
          },
        },
        { provide: SourcesService, useValue: { listSources: () => of([]) } },
        { provide: SearchesService, useValue: { listSearchRuns: () => of([]) } },
      ],
    });
    const fixture = TestBed.createComponent(ProfileDetailPage);
    fixture.componentRef.setInput('id', 'p1');
    await fixture.whenStable();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('[data-testid="search"]')).toBeNull();
  });
});
