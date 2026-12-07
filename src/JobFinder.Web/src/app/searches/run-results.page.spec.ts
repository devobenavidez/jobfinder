import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SearchesService } from '@api/services/searches.service';
import { of } from 'rxjs';
import { RunResultsPage } from './run-results.page';
import { RunDetail } from '@api/models/run-detail';
import { detail, result, summary } from './search-test-data';

const previousRuns = [
  summary(),
  summary({ id: 'r1', startedAt: '2026-12-05T08:00:00Z', total: 1, new: 1 }),
];

async function render(run: RunDetail = detail(), runs = previousRuns) {
  const getSearchRun = vi.fn(() => of(run));
  TestBed.configureTestingModule({
    imports: [RunResultsPage],
    providers: [
      provideRouter([]),
      { provide: SearchesService, useValue: { getSearchRun, listSearchRuns: () => of(runs) } },
    ],
  });
  const fixture = TestBed.createComponent(RunResultsPage);
  fixture.componentRef.setInput('id', 'p1');
  fixture.componentRef.setInput('runId', 'r2');
  await fixture.whenStable();
  await fixture.whenStable();
  fixture.detectChanges();
  return { fixture, element: fixture.nativeElement as HTMLElement, getSearchRun };
}

const cards = (element: HTMLElement) => [
  ...element.querySelectorAll<HTMLElement>('[data-testid="result-card"]'),
];

describe('RunResultsPage', () => {
  it('JOB_010_shows_source_status', async () => {
    const { element } = await render();

    const statuses = [...element.querySelectorAll('[data-testid="source-status"]')].map((e) =>
      e.textContent?.replace(/\s+/g, ' ').trim(),
    );
    expect(statuses[0]).toContain('Himalayas');
    expect(statuses[0]).toContain('consultada, 18 ofertas');
    expect(statuses[1]).toContain('Remotive');
    expect(statuses[1]).toContain('limitada hasta');
    expect(statuses[1]).toContain('datos de hace 3 h');
    expect(statuses[2]).toContain('Jobicy');
    expect(statuses[2]).toContain('falló, sin datos');
  });

  it('JOB_008_card_links_each_source_by_name', async () => {
    const { element } = await render();

    const links = [
      ...cards(element)[1].querySelectorAll<HTMLAnchorElement>('[data-testid="apply-link"]'),
    ];
    expect(links.map((a) => a.textContent?.trim())).toEqual([
      'Aplicar en Get on Board ↗',
      'Aplicar en Jobicy ↗',
    ]);
    expect(links.map((a) => a.href)).toEqual([
      'https://www.getonbrd.com/jobs/g-1',
      'https://jobicy.com/jobs/j-1',
    ]);
    expect(links.every((a) => a.target === '_blank' && a.rel.includes('noopener'))).toBe(true);
  });

  it('JOB_006_shows_score_breakdown', async () => {
    const { element } = await render();

    const first = cards(element)[0];
    expect(first.querySelector('[data-testid="score"]')?.textContent).toContain('80');
    const factors = [...first.querySelectorAll('[data-testid="score-factor"]')].map((e) =>
      e.textContent?.replace(/\s+/g, ' ').trim(),
    );
    expect(factors).toContain('+30 Título contiene: Senior (1 de 1)');
    expect(factors).toContain('+10 Elegibilidad confirmada');
  });

  it('JOB_011_retired_explanation_says_why', async () => {
    const { element } = await render(detail({ results: [result({ factors: [] })] }));

    const card = cards(element)[0];
    expect(card.querySelector('[data-testid="score"]')?.textContent).toContain('80');
    expect(card.querySelectorAll('[data-testid="score-factor"]')).toHaveLength(0);
    expect(card.querySelector('[data-testid="factors-retired"]')?.textContent).toContain(
      'términos de la fuente',
    );
  });

  it('JOB_004_shows_unconfirmed_badge', async () => {
    const { element } = await render();

    expect(cards(element)[0].textContent).not.toContain('Elegibilidad sin confirmar');
    expect(cards(element)[1].textContent).toContain('Elegibilidad sin confirmar');
    expect(cards(element)[0].textContent).toContain('Nueva');
    expect(cards(element)[1].textContent).not.toContain('Nueva');
  });

  it('JOB_009_filters_only_new', async () => {
    const { fixture, element } = await render();
    expect(cards(element)).toHaveLength(2);

    element.querySelector<HTMLInputElement>('[data-testid="only-new"] input')!.click();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(cards(element)).toHaveLength(1);
    expect(cards(element)[0].textContent).toContain('Senior .NET Developer');
  });

  it('JOB_009_sorts_by_first_seen', async () => {
    const run = detail({
      results: [
        result({
          groupId: 'old',
          score: 90,
          isNew: false,
          firstSeenAt: '2026-12-01T12:00:00Z',
          postings: [],
        }),
        result({ groupId: 'recent', score: 50, firstSeenAt: '2026-12-06T12:00:00Z' }),
      ],
    });
    run.results[0].postings = [
      { ...run.results[1].postings[0], title: 'Vista antes', externalId: 'old' },
    ];
    const { fixture, element } = await render(run);
    expect(cards(element)[0].textContent).toContain('Vista antes');

    element.querySelector<HTMLButtonElement>('[data-testid="sort-first-seen"]')!.click();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(cards(element)[0].textContent).toContain('Senior .NET Developer');
  });

  it('JOB_001_lists_previous_runs_and_opens_one', async () => {
    const { element } = await render();

    const runs = [...element.querySelectorAll<HTMLAnchorElement>('[data-testid="run-link"]')];
    expect(runs).toHaveLength(2);
    expect(runs[0].textContent).toContain('versión 2');
    expect(runs[0].textContent).toContain('2 ofertas, 1 nuevas');
    expect(runs[1].getAttribute('href')).toBe('/profiles/p1/runs/r1');
  });
});
