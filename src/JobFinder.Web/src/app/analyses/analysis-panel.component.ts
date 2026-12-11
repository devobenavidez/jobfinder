import { CommonModule } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { AgentAnalysisDetail } from '@api/models/agent-analysis-detail';
import { AgentAnalysisSummary } from '@api/models/agent-analysis-summary';
import { AnalysesStore } from './analyses.store';
import { AnalysisPollingService } from './analysis-polling.service';

/**
 * Panel de análisis de encaje (JF-007). Muestra el estado del grupo con el perfil pasado y
 * expone las acciones: pedir, copiar prompt, pegar resultado, cancelar, re-analizar. El
 * polling adaptativo se dispara por el servicio singleton, no por este componente.
 */
@Component({
  selector: 'app-analysis-panel',
  standalone: true,
  imports: [CommonModule, MatButtonModule, MatProgressSpinnerModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="analysis-panel">
      @if (saving()) {
        <mat-spinner diameter="20" aria-label="Guardando"></mat-spinner>
      }
      @if (latest(); as a) {
        <div class="status">
          <span class="badge badge-{{ a.status | lowercase }}" data-testid="analysis-badge">
            {{ statusLabel(a) }}
          </span>
          @if (a.status === 'Completed' && a.verdict) {
            <span
              class="verdict verdict-{{ a.verdict | lowercase }}"
              data-testid="analysis-verdict"
            >
              {{ verdictLabel(a.verdict) }}
            </span>
          }
          <button mat-button type="button" (click)="toggleExpanded()" data-testid="analysis-toggle">
            {{ expanded() ? 'Ocultar' : 'Ver detalle' }}
          </button>
          @if (versionMismatch()) {
            <span class="version-mismatch" data-testid="analysis-version-mismatch">
              Analizado con perfil v{{ a.profileVersion }} · plantilla {{ a.templateVersion }}
            </span>
            <button
              mat-stroked-button
              type="button"
              (click)="analyzeWithCurrentVersion()"
              data-testid="analyze-current-version"
            >
              Analizar con v{{ currentProfileVersion() }}
            </button>
          }
        </div>

        @if (expanded()) {
          <div class="detail">
            @if (loadingDetail()) {
              <p>Cargando…</p>
            } @else if (detail(); as d) {
              @if (a.status === 'Pending') {
                <p>Esperando al agente. Copia el prompt a tu agente y luego pega el JSON.</p>
                @if (d.promptText) {
                  <button mat-button type="button" (click)="copyPrompt(d.promptText)">
                    Copiar prompt
                  </button>
                }
                <label>
                  <span>Resultado del agente (JSON):</span>
                  <textarea
                    rows="6"
                    [value]="pasteDraft()"
                    (input)="onPasteDraftChange($event)"
                    placeholder='{ "templateVersion": "match.v1", "verdict": "Strong", ... }'
                    data-testid="paste-input"
                  ></textarea>
                </label>
                <button
                  mat-raised-button
                  color="primary"
                  type="button"
                  [disabled]="pasteDraft().trim().length === 0 || saving()"
                  (click)="paste()"
                  data-testid="paste-submit"
                >
                  Pegar resultado
                </button>
                <button mat-button type="button" (click)="cancel()" data-testid="cancel-analysis">
                  Cancelar análisis
                </button>
              } @else if (a.status === 'Completed' && d.result) {
                <dl class="verdict-detail">
                  <dt>Fortalezas</dt>
                  <dd>
                    @if (d.result.strengths.length === 0) {
                      <em>(ninguna)</em>
                    } @else {
                      <ul>
                        @for (s of d.result.strengths; track s) {
                          <li>{{ s }}</li>
                        }
                      </ul>
                    }
                  </dd>
                  <dt>Brechas</dt>
                  <dd>
                    @if (d.result.gaps.length === 0) {
                      <em>(ninguna)</em>
                    } @else {
                      <ul>
                        @for (g of d.result.gaps; track g) {
                          <li>{{ g }}</li>
                        }
                      </ul>
                    }
                  </dd>
                  @if (d.result.signals.length > 0) {
                    <dt>Señales</dt>
                    <dd>
                      <ul>
                        @for (sig of d.result.signals; track sig.type + sig.message) {
                          <li>
                            <strong>{{ sig.type }}</strong>: {{ sig.message }}
                          </li>
                        }
                      </ul>
                    </dd>
                  }
                </dl>
                <button mat-button type="button" (click)="reanalyze()">Re-analizar</button>
              } @else if (a.status === 'Rejected') {
                <p class="rejected">
                  El resultado del agente no pasó el esquema: {{ a.rejectedReason }}
                </p>
                <button mat-raised-button type="button" (click)="reanalyze()">Re-analizar</button>
              }

              <p class="meta">
                Plantilla {{ a.templateVersion }} · perfil v{{ a.profileVersion }} · hash
                {{ a.promptSha256.slice(0, 8) }}… · pedido {{ a.requestedAt | date: 'short' }}
              </p>
            }
          </div>
        }
      } @else {
        <button
          mat-stroked-button
          type="button"
          [disabled]="saving()"
          (click)="request()"
          data-testid="analyze-button"
        >
          Analizar con mi agente
        </button>
      }

      @if (error(); as msg) {
        <p class="error" role="alert">{{ msg }}</p>
      }
    </section>
  `,
  styles: `
    .analysis-panel {
      display: flex;
      flex-direction: column;
      gap: 8px;
      padding: 8px 0;
    }
    .status {
      display: flex;
      align-items: center;
      gap: 8px;
    }
    .badge {
      padding: 2px 8px;
      border-radius: 4px;
      font-size: 12px;
      background: var(--mat-sys-surface-container-high);
    }
    .badge-pending {
      background: var(--mat-sys-secondary-container);
    }
    .badge-completed {
      background: var(--mat-sys-tertiary-container);
    }
    .badge-rejected {
      background: var(--mat-sys-error-container);
    }
    .verdict {
      font-weight: 600;
    }
    .verdict-strong {
      color: var(--mat-sys-tertiary);
    }
    .verdict-weak {
      color: var(--mat-sys-error);
    }
    textarea {
      width: 100%;
      font-family: var(--mat-sys-plain-font-family), monospace;
      resize: vertical;
    }
    .detail {
      display: flex;
      flex-direction: column;
      gap: 8px;
    }
    .meta {
      font-size: 12px;
      opacity: 0.7;
      margin: 0;
    }
    .error {
      color: var(--mat-sys-error);
    }
    .rejected {
      color: var(--mat-sys-error);
    }
    .verdict-detail dt {
      font-weight: 600;
      margin-top: 4px;
    }
    .verdict-detail dd {
      margin: 0;
    }
    .version-mismatch {
      font-size: 12px;
      color: var(--mat-sys-on-surface-variant);
      font-style: italic;
    }
  `,
})
export class AnalysisPanelComponent {
  readonly groupId = input.required<string>();
  readonly profileId = input.required<string>();
  /** Versión vigente del perfil ahora. Si es mayor a la del último análisis, se ofrece re-analizar con la nueva (AGT-004). */
  readonly currentProfileVersion = input<number | null>(null);

  private readonly store = inject(AnalysesStore);
  // Instanciar el polling (ignora el valor): aseguramos que el singleton esté vivo.
  private readonly _polling = inject(AnalysisPollingService);

  protected readonly expanded = signal(false);
  protected readonly pasteDraft = signal('');

  protected readonly latest = computed<AgentAnalysisSummary | null>(() =>
    this.store.latestForGroup()(this.groupId()),
  );
  /** AGT-004: el análisis es de una versión vieja del perfil, hay una más nueva ahora. */
  protected readonly versionMismatch = computed<boolean>(() => {
    const current = this.currentProfileVersion();
    const latest = this.latest();
    return current !== null && latest !== null && latest.profileVersion < current;
  });
  protected readonly detail = computed<AgentAnalysisDetail | null>(() => {
    const current = this.store.current();
    if (!current) return null;
    return current.summary.id === this.latest()?.id ? current : null;
  });
  protected readonly saving = this.store.saving;
  protected readonly loadingDetail = this.store.loading;
  protected readonly error = this.store.error;

  constructor() {
    effect(() => {
      // Cada vez que cambia el grupo, cargamos su histórico.
      const groupId = this.groupId();
      untracked(() => void this.store.refreshForGroup(groupId));
    });
  }

  protected statusLabel(a: AgentAnalysisSummary): string {
    switch (a.status) {
      case 'Pending':
        return 'Esperando al agente';
      case 'Completed':
        return 'Listo';
      case 'Rejected':
        return 'Rechazado';
      default:
        return a.status;
    }
  }

  protected verdictLabel(v: 'Strong' | 'Partial' | 'Weak'): string {
    return v === 'Strong' ? 'Fuerte' : v === 'Partial' ? 'Parcial' : 'Débil';
  }

  protected toggleExpanded(): void {
    const next = !this.expanded();
    this.expanded.set(next);
    if (next) {
      const id = this.latest()?.id;
      if (id) {
        void this.store.open(id);
      }
    } else {
      this.store.close();
    }
  }

  protected request(): void {
    void this.store.request(this.groupId(), this.profileId()).then((created) => {
      if (created) {
        this.expanded.set(true);
        void this.store.open(created.id);
      }
    });
  }

  /**
   * AGT-004: el perfil vigente subió desde el último análisis. Crear uno nuevo con la versión
   * actual; la fila vieja se conserva (histórico por combinación perfil × plantilla). No se
   * destruye nada: no requiere confirmación como "Re-analizar".
   */
  protected analyzeWithCurrentVersion(): void {
    this.request();
  }

  protected copyPrompt(text: string): void {
    void navigator.clipboard?.writeText(text);
  }

  protected onPasteDraftChange(event: Event): void {
    this.pasteDraft.set((event.target as HTMLTextAreaElement).value);
  }

  protected paste(): void {
    const id = this.latest()?.id;
    if (!id) return;
    void this.store.paste(id, this.pasteDraft()).then((detail) => {
      if (detail) this.pasteDraft.set('');
    });
  }

  protected cancel(): void {
    const id = this.latest()?.id;
    if (!id) return;
    if (!confirm('¿Cancelar este análisis?')) return;
    void this.store.cancel(id);
  }

  protected reanalyze(): void {
    const id = this.latest()?.id;
    if (!id) return;
    if (!confirm('Esto reemplaza el análisis existente. ¿Continuar?')) return;
    void this.store.reanalyze(id);
  }
}
