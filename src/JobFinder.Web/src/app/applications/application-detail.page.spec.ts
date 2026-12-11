import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { ApplicationDetail } from '@api/models/application-detail';
import { AnalysesService } from '@api/services/analyses.service';
import { ApplicationsService } from '@api/services/applications.service';
import { of } from 'rxjs';
import { ApplicationDetailPage } from './application-detail.page';
import { application } from './application-test-data';

async function render(detail: ApplicationDetail = application()) {
  const deleteApplication = vi.fn(() => of(undefined));
  TestBed.configureTestingModule({
    imports: [ApplicationDetailPage],
    providers: [
      provideRouter([]),
      {
        provide: ApplicationsService,
        useValue: { getApplication: () => of(detail), deleteApplication },
      },
      { provide: AnalysesService, useValue: { listAnalyses: () => of([]) } },
    ],
  });
  const fixture = TestBed.createComponent(ApplicationDetailPage);
  fixture.componentRef.setInput('id', detail.summary.id);
  await fixture.whenStable();
  fixture.detectChanges();
  return { fixture, element: fixture.nativeElement as HTMLElement, deleteApplication };
}

describe('ApplicationDetailPage', () => {
  it('APP_006_delete_asks_for_confirmation', async () => {
    const { fixture, element, deleteApplication } = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);

    element.querySelector<HTMLButtonElement>('[data-testid="delete"]')!.click();
    fixture.detectChanges();

    expect(deleteApplication).not.toHaveBeenCalled();
    const confirmation = element.querySelector('[data-testid="delete-confirmation"]');
    expect(confirmation?.textContent).toContain('para siempre');
    expect(element.querySelector('[data-testid="confirm-delete"]')?.textContent?.trim()).toBe(
      'Sí, eliminar definitivamente',
    );

    element.querySelector<HTMLButtonElement>('[data-testid="confirm-delete"]')!.click();
    await fixture.whenStable();

    expect(deleteApplication).toHaveBeenCalledWith({ id: 'a1' });
    expect(navigate).toHaveBeenCalledWith('/applications');
  });

  it('APP_007_shows_retired_content_notice', async () => {
    const { element } = await render(
      application(
        { sourceName: 'Get on Board' },
        {
          content: null,
          contentNotice: 'Oferta de Get on Board: contenido retirado según sus términos.',
        },
      ),
    );

    expect(element.querySelector('[data-testid="content"]')).toBeNull();
    expect(element.querySelector('[data-testid="content-notice"]')?.textContent?.trim()).toBe(
      'Oferta de Get on Board: contenido retirado según sus términos.',
    );
    expect(element.textContent).toContain('Senior .NET Developer');
  });

  it('APP_004_history_shows_each_change_with_note', async () => {
    const { element } = await render(
      application(
        { status: 'Rejected' },
        {
          nextStatuses: [],
          canReopen: true,
          events: [
            ...application().events,
            {
              id: 'e2',
              at: '2026-12-03T12:00:00Z',
              kind: 'Status',
              fromStatus: 'Applied',
              toStatus: 'Rejected',
              note: 'No siguieron',
            },
          ],
        },
      ),
    );

    const events = [...element.querySelectorAll('[data-testid="event"]')].map((e) =>
      e.textContent?.replace(/\s+/g, ' ').trim(),
    );
    expect(events[1]).toContain('Postulada → Rechazada — No siguieron');
    expect(element.querySelector('[data-testid="next-status"]')).toBeNull();
    expect(element.querySelector('[data-testid="reopen"]')).not.toBeNull();
  });

  it('APP_009_shows_closed_notice', async () => {
    const { element } = await render(
      application({ closed: { sourceName: 'Jobicy', closedAt: '2026-12-05T12:00:00Z' } }),
    );

    const notice = element.querySelector('[data-testid="closed-notice"]')?.textContent;
    expect(notice).toContain('La oferta cerró en Jobicy el');
    expect(notice).toContain('Tu postulación no cambia');
    expect(element.querySelector('[data-testid="status"]')?.textContent?.trim()).toBe('Postulada');
  });

  it('APP_009_open_posting_has_no_notice', async () => {
    const { element } = await render();

    expect(element.querySelector('[data-testid="closed-notice"]')).toBeNull();
  });
});
