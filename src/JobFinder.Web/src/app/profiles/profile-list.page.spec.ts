import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ProfileSummary } from '@api/models/profile-summary';
import { ProfilesService } from '@api/services/profiles.service';
import { SourcesService } from '@api/services/sources.service';
import { of } from 'rxjs';
import { ProfileListPage } from './profile-list.page';

const active: ProfileSummary = {
  id: 'p1',
  name: '.NET',
  currentVersion: 2,
  archived: false,
  createdAt: '2026-12-01T00:00:00Z',
  updatedAt: '2026-12-02T00:00:00Z',
};

describe('ProfileListPage', () => {
  it('PRF_005_lists_active_profiles_and_archives_one', async () => {
    let listed: ProfileSummary[] = [active];
    const archived: string[] = [];
    TestBed.configureTestingModule({
      imports: [ProfileListPage],
      providers: [
        provideRouter([]),
        {
          provide: ProfilesService,
          useValue: {
            listProfiles: () => of(listed),
            archiveProfile: ({ id }: { id: string }) => (
              archived.push(id),
              (listed = []),
              of({ ...active, archived: true })
            ),
          },
        },
        { provide: SourcesService, useValue: { listSources: () => of([]) } },
      ],
    });
    const fixture = TestBed.createComponent(ProfileListPage);
    await fixture.whenStable();
    const element: HTMLElement = fixture.nativeElement;

    expect(element.querySelector('[data-testid="profile-row"]')?.textContent).toContain('.NET');
    expect(element.querySelector('[data-testid="profile-row"]')?.textContent).toContain(
      'versión 2',
    );

    (element.querySelector('[data-testid="archive"]') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(archived).toEqual(['p1']);
    expect(element.querySelector('[data-testid="profile-row"]')).toBeNull();
    expect(element.querySelector('[data-testid="empty"]')).not.toBeNull();
  });
});
