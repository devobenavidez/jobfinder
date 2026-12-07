import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ProfileDetail } from '@api/models/profile-detail';
import { ProfileVersionItem } from '@api/models/profile-version-item';
import { ProfilesService } from '@api/services/profiles.service';
import { SourcesService } from '@api/services/sources.service';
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
});
