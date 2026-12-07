import { ApplicationDetail } from '@api/models/application-detail';
import { ApplicationSummary } from '@api/models/application-summary';

export function summary(overrides: Partial<ApplicationSummary> = {}): ApplicationSummary {
  return {
    id: 'a1',
    origin: 'Search',
    title: 'Senior .NET Developer',
    company: 'Acme',
    sourceName: 'Himalayas',
    status: 'Applied',
    appliedAt: '2026-12-01T12:00:00Z',
    lastActivityAt: '2026-12-01T12:00:00Z',
    daysSinceActivity: 6,
    stale: false,
    archived: false,
    profileId: 'p1',
    ...overrides,
  };
}

export function application(
  overrides: Partial<ApplicationSummary> = {},
  detail: Partial<ApplicationDetail> = {},
): ApplicationDetail {
  return {
    summary: summary(overrides),
    groupId: 'g1',
    sourceId: 'himalayas',
    applyUrl: 'https://himalayas.app/jobs/h1',
    profileVersion: 2,
    profileName: '.NET',
    cvLabel: 'CV-2026',
    archivedAt: null,
    staleAfterDays: 21,
    content: {
      title: 'Senior .NET Developer',
      company: 'Acme',
      description: 'APIs con .NET.',
      mode: 'Remote',
      countries: [],
      regions: ['LATAM'],
      salary: null,
      seniority: 'Senior',
      detailUrl: null,
      publishedAt: null,
    },
    contentNotice: null,
    nextStatuses: ['InProcess', 'Offer', 'Accepted', 'Rejected', 'Withdrawn'],
    canReopen: false,
    events: [
      {
        id: 'e1',
        at: '2026-12-01T12:00:00Z',
        kind: 'Created',
        fromStatus: null,
        toStatus: 'Applied',
        note: null,
      },
    ],
    ...detail,
  };
}
