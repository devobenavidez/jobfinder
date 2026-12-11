import { TestBed } from '@angular/core/testing';
import { AgentAnalysisDetail } from '@api/models/agent-analysis-detail';
import { AgentAnalysisSummary } from '@api/models/agent-analysis-summary';
import { AnalysesService } from '@api/services/analyses.service';
import { of } from 'rxjs';
import { AnalysisPanelComponent } from './analysis-panel.component';

function pending(groupId = 'g1', id = 'a1'): AgentAnalysisSummary {
  return {
    id,
    groupId,
    profileId: 'p1',
    profileVersion: 1,
    templateVersion: 'match.v1',
    promptSha256: '0'.repeat(64),
    status: 'Pending',
    verdict: null,
    rejectedReason: null,
    requestedAt: '2026-12-09T10:00:00Z',
    completedAt: null,
  };
}

function completed(groupId = 'g1', id = 'a2'): AgentAnalysisSummary {
  return {
    id,
    groupId,
    profileId: 'p1',
    profileVersion: 1,
    templateVersion: 'match.v1',
    promptSha256: '0'.repeat(64),
    status: 'Completed',
    verdict: 'Strong',
    rejectedReason: null,
    requestedAt: '2026-12-09T10:00:00Z',
    completedAt: '2026-12-09T10:01:00Z',
  };
}

async function render(
  initial: AgentAnalysisSummary[] = [],
  extra: Partial<AnalysesService> = {},
  inputs: { currentProfileVersion?: number } = {},
) {
  const listAnalyses = vi.fn(() => of(initial));
  const createAnalysis = vi.fn(() => of(pending()));
  const getAnalysis = vi.fn((params: { id: string }) => {
    const summary = initial.find((a) => a.id === params.id) ?? pending('g1', params.id);
    const detail: AgentAnalysisDetail = { summary, promptText: '## Perfil ...', result: null };
    return of(detail);
  });
  const pasteAnalysisResult = vi.fn(() =>
    of<AgentAnalysisDetail>({
      summary: completed('g1', initial[0]?.id ?? 'a1'),
      promptText: null,
      result: {
        templateVersion: 'match.v1',
        verdict: 'Strong',
        strengths: ['Sólido en .NET.'],
        gaps: [],
        signals: [],
      },
    }),
  );
  const cancelAnalysis = vi.fn(() => of(undefined));
  const reanalyzeAnalysis = vi.fn(() => of(pending()));

  TestBed.configureTestingModule({
    imports: [AnalysisPanelComponent],
    providers: [
      {
        provide: AnalysesService,
        useValue: {
          listAnalyses,
          createAnalysis,
          getAnalysis,
          pasteAnalysisResult,
          cancelAnalysis,
          reanalyzeAnalysis,
          ...extra,
        },
      },
    ],
  });

  const fixture = TestBed.createComponent(AnalysisPanelComponent);
  fixture.componentRef.setInput('groupId', 'g1');
  fixture.componentRef.setInput('profileId', 'p1');
  if (inputs.currentProfileVersion !== undefined) {
    fixture.componentRef.setInput('currentProfileVersion', inputs.currentProfileVersion);
  }
  await fixture.whenStable();
  fixture.detectChanges();
  await fixture.whenStable();
  fixture.detectChanges();
  return {
    fixture,
    element: fixture.nativeElement as HTMLElement,
    listAnalyses,
    createAnalysis,
    pasteAnalysisResult,
    cancelAnalysis,
    reanalyzeAnalysis,
  };
}

describe('AnalysisPanelComponent', () => {
  it('AGT_005_card_shows_pending_badge_after_request', async () => {
    const { fixture, element, createAnalysis } = await render();
    expect(element.querySelector('[data-testid="analyze-button"]')).toBeTruthy();

    element.querySelector<HTMLButtonElement>('[data-testid="analyze-button"]')!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(createAnalysis).toHaveBeenCalledWith({ body: { groupId: 'g1', profileId: 'p1' } });
    expect(element.querySelector('[data-testid="analysis-badge"]')?.textContent?.trim()).toBe(
      'Esperando al agente',
    );
  });

  it('AGT_005_card_shows_verdict_when_listo', async () => {
    const { element } = await render([completed()]);

    expect(element.querySelector('[data-testid="analysis-verdict"]')?.textContent?.trim()).toBe(
      'Fuerte',
    );
    expect(element.querySelector('[data-testid="analysis-badge"]')?.textContent?.trim()).toBe(
      'Listo',
    );
  });

  it('AGT_004_card_shows_version_mismatch_and_reanalyze', async () => {
    // Un análisis existente de la versión 1, pero el perfil vigente está en la 2.
    const old = { ...completed(), profileVersion: 1 };
    const { fixture, element, createAnalysis } = await render(
      [old],
      {},
      { currentProfileVersion: 2 },
    );

    const mismatch = element.querySelector('[data-testid="analysis-version-mismatch"]');
    expect(mismatch?.textContent?.trim()).toContain('v1');
    const button = element.querySelector<HTMLButtonElement>(
      '[data-testid="analyze-current-version"]',
    )!;
    expect(button.textContent?.trim()).toBe('Analizar con v2');

    button.click();
    await fixture.whenStable();

    expect(createAnalysis).toHaveBeenCalledWith({ body: { groupId: 'g1', profileId: 'p1' } });
  });

  it('AGT_009_cancel_shows_confirm', async () => {
    // Un Pending, con el panel expandido para exponer el botón "Cancelar análisis".
    const { fixture, element, cancelAnalysis } = await render([pending()]);
    element.querySelector<HTMLButtonElement>('[data-testid="analysis-toggle"]')!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const confirmSpy = vi.spyOn(window, 'confirm');

    // 1) El usuario cancela el prompt → no se llama al endpoint.
    confirmSpy.mockReturnValueOnce(false);
    element.querySelector<HTMLButtonElement>('[data-testid="cancel-analysis"]')!.click();
    await fixture.whenStable();
    expect(confirmSpy).toHaveBeenCalledWith('¿Cancelar este análisis?');
    expect(cancelAnalysis).not.toHaveBeenCalled();

    // 2) El usuario confirma → el cancel ocurre.
    confirmSpy.mockReturnValueOnce(true);
    element.querySelector<HTMLButtonElement>('[data-testid="cancel-analysis"]')!.click();
    await fixture.whenStable();
    expect(cancelAnalysis).toHaveBeenCalledWith({ id: 'a1' });

    confirmSpy.mockRestore();
  });

  it('AGT_011_paste_dialog_validates', async () => {
    const { fixture, element, pasteAnalysisResult } = await render([pending()]);
    element.querySelector<HTMLButtonElement>('[data-testid="analysis-toggle"]')!.click();
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const textarea = element.querySelector<HTMLTextAreaElement>('[data-testid="paste-input"]')!;
    textarea.value =
      '{"templateVersion":"match.v1","verdict":"Strong","strengths":[],"gaps":[],"signals":[]}';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    element.querySelector<HTMLButtonElement>('[data-testid="paste-submit"]')!.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(pasteAnalysisResult).toHaveBeenCalled();
  });
});
