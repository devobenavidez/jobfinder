import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ApplicationDetail } from '@api/models/application-detail';
import { MarkAppliedRequest } from '@api/models/mark-applied-request';
import { AnalysesService } from '@api/services/analyses.service';
import { ApplicationsService } from '@api/services/applications.service';
import { SearchesService } from '@api/services/searches.service';
import { HttpErrorResponse } from '@angular/common/http';
import { of, throwError } from 'rxjs';
import { application } from '../applications/application-test-data';
import { RunResultsPage } from './run-results.page';
import { RunDetail } from '@api/models/run-detail';
import { BlockCompanyRequest } from '@api/models/block-company-request';
import { BlockedCompanyItem } from '@api/models/blocked-company-item';
import { HiddenGroupItem } from '@api/models/hidden-group-item';
import { HideGroupRequest } from '@api/models/hide-group-request';
import { detail, result, summary } from './search-test-data';

const previousRuns = [
  summary(),
  summary({ id: 'r1', startedAt: '2026-12-05T08:00:00Z', total: 1, new: 1 }),
];

async function render(run: RunDetail = detail(), runs = previousRuns) {
  const getSearchRun = vi.fn(() => of(run));
  const markApplied = vi.fn(({ body }: { body: MarkAppliedRequest }) =>
    of<ApplicationDetail>(
      application({ id: 'a-new', title: body.title ?? 'Senior .NET Developer' }),
    ),
  );
  const hideGroup = vi.fn(({ body }: { body: HideGroupRequest }) =>
    of<HiddenGroupItem>({
      groupId: body.groupId!,
      reason: body.reason ?? null,
      createdAt: '2026-12-07T10:00:00Z',
      title: 'Senior .NET Developer',
      company: 'Acme',
      sources: ['Himalayas'],
    }),
  );
  const blockCompany = vi.fn(({ body }: { body: BlockCompanyRequest }) =>
    of<BlockedCompanyItem>({
      id: 'b1',
      companyName: body.company!,
      createdAt: '2026-12-07T10:00:00Z',
      applications: 2,
    }),
  );
  TestBed.configureTestingModule({
    imports: [RunResultsPage],
    providers: [
      provideRouter([]),
      {
        provide: SearchesService,
        useValue: { getSearchRun, listSearchRuns: () => of(runs), hideGroup, blockCompany },
      },
      { provide: ApplicationsService, useValue: { markApplied } },
      { provide: AnalysesService, useValue: { listAnalyses: () => of([]) } },
    ],
  });
  const fixture = TestBed.createComponent(RunResultsPage);
  fixture.componentRef.setInput('id', 'p1');
  fixture.componentRef.setInput('runId', 'r2');
  await fixture.whenStable();
  await fixture.whenStable();
  fixture.detectChanges();
  return {
    fixture,
    element: fixture.nativeElement as HTMLElement,
    getSearchRun,
    markApplied,
    hideGroup,
    blockCompany,
  };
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

  it('APP_001_mark_applied_button_creates_application', async () => {
    const { fixture, element, markApplied } = await render();
    const first = () => cards(element)[0];
    expect(first().querySelector('[data-testid="applied-badge"]')).toBeNull();

    first().querySelector<HTMLButtonElement>('[data-testid="mark-applied"]')!.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(markApplied).toHaveBeenCalledWith({
      body: {
        runId: 'r2',
        groupId: 'g1',
        sourceId: 'himalayas',
        externalId: 'h1',
        title: null,
        company: null,
      },
    });
    const badge = first().querySelector<HTMLAnchorElement>('[data-testid="applied-badge"]');
    expect(badge?.textContent?.trim()).toBe('Postulada');
    expect(badge?.getAttribute('href')).toBe('/applications/a-new');
    expect(first().querySelector('[data-testid="mark-applied"]')).toBeNull();
  });

  it('APP_007_expiring_source_asks_to_confirm_title_and_company', async () => {
    const run = detail();
    run.results[1].postings[0] = { ...run.results[1].postings[0], contentExpires: true };
    const { fixture, element, markApplied } = await render(run);
    const card = () => cards(element)[1];

    card().querySelectorAll<HTMLButtonElement>('[data-testid="mark-applied"]')[0].click();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(markApplied).not.toHaveBeenCalled();
    const title = card().querySelector<HTMLInputElement>('[data-testid="confirm-title"]')!;
    expect(title.value).toBe('Arquitecto .NET');
    expect(card().querySelector<HTMLInputElement>('[data-testid="confirm-company"]')!.value).toBe(
      'Globex',
    );
    title.value = 'Arquitecto .NET (remoto)';
    title.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    card().querySelector<HTMLButtonElement>('[data-testid="confirm-applied-save"]')!.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(markApplied).toHaveBeenCalledWith({
      body: {
        runId: 'r2',
        groupId: 'g2',
        sourceId: 'getonbrd',
        externalId: 'g-1',
        title: 'Arquitecto .NET (remoto)',
        company: 'Globex',
      },
    });
    expect(card().querySelector('[data-testid="confirm-applied"]')).toBeNull();
    expect(card().querySelector('[data-testid="applied-badge"]')).not.toBeNull();
  });

  it('APP_007_confirmation_shows_api_validation_errors', async () => {
    const run = detail();
    run.results[1].postings[0] = { ...run.results[1].postings[0], contentExpires: true };
    const { fixture, element, markApplied } = await render(run);
    markApplied.mockImplementation(() =>
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            error: { errors: { title: ['El título admite hasta 300 caracteres.'] } },
          }),
      ),
    );
    const card = () => cards(element)[1];

    card().querySelectorAll<HTMLButtonElement>('[data-testid="mark-applied"]')[0].click();
    fixture.detectChanges();
    card().querySelector<HTMLButtonElement>('[data-testid="confirm-applied-save"]')!.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(card().querySelector('[data-testid="confirm-applied"]')).not.toBeNull();
    expect(card().querySelector('[data-testid="confirm-error"]')?.textContent?.trim()).toBe(
      'El título admite hasta 300 caracteres.',
    );
  });

  it('APP_008_card_shows_applied_badge', async () => {
    const { element } = await render(
      detail({ results: [result({ application: { id: 'a1', status: 'InProcess' } })] }),
    );

    const badge = cards(element)[0].querySelector<HTMLAnchorElement>(
      '[data-testid="applied-badge"]',
    );
    expect(badge?.textContent?.trim()).toBe('Postulada (En proceso)');
    expect(badge?.getAttribute('href')).toBe('/applications/a1');
    expect(cards(element)[0].querySelector('[data-testid="mark-applied"]')).toBeNull();
  });

  it('JOB_001_lists_previous_runs_and_opens_one', async () => {
    const { element } = await render();

    const runs = [...element.querySelectorAll<HTMLAnchorElement>('[data-testid="run-link"]')];
    expect(runs).toHaveLength(2);
    expect(runs[0].textContent).toContain('versión 2');
    expect(runs[0].textContent).toContain('2 ofertas, 1 nuevas');
    expect(runs[1].getAttribute('href')).toBe('/profiles/p1/runs/r1');
  });

  it('JOB_013_card_hides_with_optional_reason', async () => {
    const { fixture, element, hideGroup, getSearchRun } = await render();
    const card = cards(element)[0];

    card.querySelector<HTMLButtonElement>('[data-testid="hide"]')!.click();
    fixture.detectChanges();
    const reason = card.querySelector<HTMLInputElement>('[data-testid="hide-reason"]')!;
    reason.value = 'Pide presencial';
    reason.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    card.querySelector<HTMLButtonElement>('[data-testid="exclude-confirm"]')!.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(hideGroup).toHaveBeenCalledWith({ body: { groupId: 'g1', reason: 'Pide presencial' } });
    expect(getSearchRun).toHaveBeenCalledTimes(2); // se relee para mostrar la marca (JOB-014)
    expect(element.querySelector('[data-testid="exclude-form"]')).toBeNull();
  });

  it('JOB_013_hide_without_reason_sends_null', async () => {
    const { fixture, element, hideGroup } = await render();
    const card = cards(element)[0];

    card.querySelector<HTMLButtonElement>('[data-testid="hide"]')!.click();
    fixture.detectChanges();
    card.querySelector<HTMLButtonElement>('[data-testid="exclude-confirm"]')!.click();
    await fixture.whenStable();

    expect(hideGroup).toHaveBeenCalledWith({ body: { groupId: 'g1', reason: null } });
  });

  it('JOB_013_applied_card_has_no_hide_button', async () => {
    const { element } = await render(
      detail({ results: [result({ application: { id: 'a1', status: 'Applied' } })] }),
    );

    expect(cards(element)[0].querySelector('[data-testid="hide"]')).toBeNull();
    expect(cards(element)[0].querySelector('[data-testid="block"]')).not.toBeNull();
  });

  it('JOB_012_card_blocks_company', async () => {
    const { fixture, element, blockCompany } = await render();
    const card = cards(element)[0];
    const company = result().postings[0].company;

    card.querySelector<HTMLButtonElement>('[data-testid="block"]')!.click();
    fixture.detectChanges();
    expect(card.querySelector('[data-testid="exclude-form"]')?.textContent).toContain(
      'Tus postulaciones no cambian',
    );
    card.querySelector<HTMLButtonElement>('[data-testid="exclude-confirm"]')!.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(blockCompany).toHaveBeenCalledWith({ body: { company } });
    expect(element.querySelector('[data-testid="blocked-notice"]')?.textContent).toContain(
      'Tiene 2 postulaciones; no cambian.',
    );
  });

  it('JOB_014_previous_run_shows_marks', async () => {
    const { element } = await render(
      detail({
        results: [
          result({ groupId: 'h', hidden: true }),
          result({ groupId: 'b', companyBlocked: true }),
          result({ groupId: 'c', closed: true }),
        ],
      }),
    );

    const [hidden, blocked, closed] = cards(element);
    expect(hidden.querySelector('[data-testid="mark-hidden"]')?.textContent).toContain('Oculta');
    expect(hidden.querySelector('[data-testid="hide"]')).toBeNull();
    expect(blocked.querySelector('[data-testid="mark-blocked"]')?.textContent).toContain(
      'Empresa bloqueada',
    );
    expect(blocked.querySelector('[data-testid="block"]')).toBeNull();
    expect(closed.querySelector('[data-testid="mark-closed"]')?.textContent).toContain('Cerrada');
  });
});
