import { TestBed } from '@angular/core/testing';
import { AgentAnalysisSummary } from '@api/models/agent-analysis-summary';
import { AnalysesService } from '@api/services/analyses.service';
import { of } from 'rxjs';
import { AnalysesStore } from './analyses.store';
import { AnalysisPollingService } from './analysis-polling.service';

function pending(id = 'a1', groupId = 'g1'): AgentAnalysisSummary {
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

function completed(id = 'a1', groupId = 'g1'): AgentAnalysisSummary {
  return { ...pending(id, groupId), status: 'Completed', verdict: 'Strong' };
}

function setVisibility(state: 'visible' | 'hidden'): void {
  Object.defineProperty(document, 'visibilityState', { value: state, configurable: true });
  document.dispatchEvent(new Event('visibilitychange'));
}

describe('AnalysisPollingService', () => {
  let getAnalysis: ReturnType<typeof vi.fn>;
  let listAnalyses: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    vi.useFakeTimers();
    getAnalysis = vi.fn(({ id }: { id: string }) =>
      of({ summary: pending(id), promptText: null, result: null }),
    );
    listAnalyses = vi.fn(() => of([] as AgentAnalysisSummary[]));

    TestBed.configureTestingModule({
      providers: [
        {
          provide: AnalysesService,
          useValue: {
            listAnalyses,
            getAnalysis,
            createAnalysis: vi.fn(),
            cancelAnalysis: vi.fn(),
            pasteAnalysisResult: vi.fn(),
            reanalyzeAnalysis: vi.fn(),
          },
        },
      ],
    });
    setVisibility('visible');
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('AGT_UI_polling_stops_when_no_pending', async () => {
    const store = TestBed.inject(AnalysesStore);
    // Colocamos un Pending en el store manualmente (atajo: llamar refreshById via getAnalysis).
    TestBed.inject(AnalysisPollingService);
    await store.refreshById('a1'); // merge pending('a1')

    expect(store.hasPending()).toBe(true);
    getAnalysis.mockClear();

    // Pasa un tick de polling: refrescó el pendiente.
    await vi.advanceTimersByTimeAsync(3000);
    expect(getAnalysis).toHaveBeenCalledTimes(1);

    // El pendiente pasa a Completed: el store ya no tiene pendientes y el timer se apaga.
    getAnalysis.mockImplementation(({ id }: { id: string }) =>
      of({ summary: completed(id), promptText: null, result: null }),
    );
    await store.refreshById('a1');
    expect(store.hasPending()).toBe(false);

    getAnalysis.mockClear();
    await vi.advanceTimersByTimeAsync(10_000);
    expect(getAnalysis).not.toHaveBeenCalled();
  });

  it('AGT_UI_polling_pauses_on_visibility_hidden', async () => {
    const store = TestBed.inject(AnalysesStore);
    TestBed.inject(AnalysisPollingService);
    await store.refreshById('a1'); // registra pending
    expect(store.hasPending()).toBe(true);

    // En foreground se poll-ea cada 3 s.
    getAnalysis.mockClear();
    await vi.advanceTimersByTimeAsync(3000);
    expect(getAnalysis).toHaveBeenCalledTimes(1);

    // Pestaña va a background: el timer se detiene.
    setVisibility('hidden');
    getAnalysis.mockClear();
    await vi.advanceTimersByTimeAsync(10_000);
    expect(getAnalysis).not.toHaveBeenCalled();

    // Vuelve a foreground: un poll inmediato + se reanuda el timer.
    setVisibility('visible');
    await Promise.resolve();
    await Promise.resolve();
    expect(getAnalysis.mock.calls.length).toBeGreaterThanOrEqual(1);
  });
});
