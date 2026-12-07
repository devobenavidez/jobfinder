import { PostingLink } from '@api/models/posting-link';
import { RunDetail } from '@api/models/run-detail';
import { RunResultItem } from '@api/models/run-result-item';
import { RunSummary } from '@api/models/run-summary';

export function link(overrides: Partial<PostingLink> = {}): PostingLink {
  return {
    sourceId: 'himalayas',
    sourceName: 'Himalayas',
    externalId: 'h1',
    title: 'Senior .NET Developer',
    company: 'Acme',
    applyUrl: 'https://himalayas.app/jobs/h1',
    detailUrl: null,
    mode: 'Remote',
    countries: [],
    regions: ['LATAM'],
    salary: null,
    seniority: 'Senior',
    publishedAt: '2026-12-05T10:00:00Z',
    ...overrides,
  };
}

export function result(overrides: Partial<RunResultItem> = {}): RunResultItem {
  return {
    groupId: 'g1',
    score: 80,
    factors: [
      { key: 'title-terms', points: 30, detail: 'Título contiene: Senior (1 de 1)' },
      { key: 'keywords-title', points: 20, detail: 'Palabras clave en el título: .NET (1 de 1)' },
      {
        key: 'keywords-description',
        points: 20,
        detail: 'Palabras clave en la descripción: .NET (1 de 1)',
      },
      { key: 'eligibility', points: 10, detail: 'Elegibilidad confirmada' },
    ],
    eligibilityConfirmed: true,
    isNew: true,
    firstSeenAt: '2026-12-06T12:00:00Z',
    postings: [link()],
    ...overrides,
  };
}

export function summary(overrides: Partial<RunSummary> = {}): RunSummary {
  return {
    id: 'r2',
    profileId: 'p1',
    profileVersion: 2,
    startedAt: '2026-12-06T12:00:00Z',
    finishedAt: '2026-12-06T12:00:05Z',
    total: 2,
    new: 1,
    sources: [
      {
        sourceId: 'himalayas',
        sourceName: 'Himalayas',
        state: 'Queried',
        postings: 18,
        dataFetchedAt: null,
        limitedUntil: null,
      },
      {
        sourceId: 'remotive',
        sourceName: 'Remotive',
        state: 'Limited',
        postings: 5,
        dataFetchedAt: '2026-12-06T09:00:00Z',
        limitedUntil: '2026-12-06T14:00:00Z',
      },
      {
        sourceId: 'jobicy',
        sourceName: 'Jobicy',
        state: 'Failed',
        postings: 0,
        dataFetchedAt: null,
        limitedUntil: null,
      },
    ],
    ...overrides,
  };
}

export function detail(overrides: Partial<RunDetail> = {}): RunDetail {
  return {
    run: summary(),
    results: [
      result(),
      result({
        groupId: 'g2',
        score: 40,
        isNew: false,
        eligibilityConfirmed: false,
        firstSeenAt: '2026-12-01T12:00:00Z',
        postings: [
          link({
            sourceId: 'getonbrd',
            sourceName: 'Get on Board',
            externalId: 'g-1',
            title: 'Arquitecto .NET',
            company: 'Globex',
            applyUrl: 'https://www.getonbrd.com/jobs/g-1',
            regions: [],
          }),
          link({
            sourceId: 'jobicy',
            sourceName: 'Jobicy',
            externalId: 'j-1',
            title: 'Arquitecto .NET',
            company: 'Globex S.A.S.',
            applyUrl: 'https://jobicy.com/jobs/j-1',
            regions: [],
          }),
        ],
      }),
    ],
    ...overrides,
  };
}
