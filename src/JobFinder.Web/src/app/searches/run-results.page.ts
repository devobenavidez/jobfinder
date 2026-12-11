import { DatePipe, formatDate } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  LOCALE_ID,
  signal,
  untracked,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { RouterLink } from '@angular/router';
import { PostingLink } from '@api/models/posting-link';
import { RunResultItem } from '@api/models/run-result-item';
import { SourceRunStatus } from '@api/models/source-run-status';
import { AnalysisPanelComponent } from '../analyses/analysis-panel.component';
import { appliedBadge } from '../applications/application-text';
import { ApplicationsStore } from '../applications/applications.store';
import { ExclusionsStore } from './exclusions.store';
import { modeLabel, placeLabel, sameOffer, sourceStatusLabel } from './search-text';
import { SearchRunsStore } from './search-runs.store';

type SortBy = 'score' | 'firstSeen';

/** Ocultar la oferta o bloquear su empresa, esperando confirmación en la tarjeta (JOB-012, JOB-013). */
interface Excluding {
  groupId: string;
  kind: 'hide' | 'block';
  company: string;
  reason: string;
}

/** Enlace que espera que el usuario confirme título y empresa (APP-007). */
interface Confirming {
  groupId: string;
  posting: PostingLink;
  title: string;
  company: string;
}

/**
 * Resultados de una ejecución (JF-005): estado de cada fuente, una tarjeta por oferta con su puntaje
 * explicado y un enlace por fuente (JOB-008), y las ejecuciones anteriores del perfil.
 */
@Component({
  selector: 'app-run-results-page',
  imports: [
    RouterLink,
    DatePipe,
    MatButtonModule,
    MatCardModule,
    MatCheckboxModule,
    AnalysisPanelComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="flex flex-col gap-4">
      <a mat-button [routerLink]="['/profiles', id()]" class="self-start">← Perfil</a>

      @if (store.error() ?? applications.error() ?? exclusions.error(); as error) {
        <p role="alert" class="rounded-md bg-error/10 p-3 text-error-ink">{{ error }}</p>
      }

      @if (store.current(); as current) {
        <div>
          <h2 class="text-2xl font-semibold text-fg">Resultados</h2>
          <p class="text-fg-secondary">
            {{ current.run.startedAt | date: 'medium' }} · versión
            {{ current.run.profileVersion }} · {{ current.results.length }} ofertas
          </p>
        </div>

        <ul
          class="flex flex-col gap-1 rounded-md border border-border bg-surface p-3"
          aria-label="Fuentes"
        >
          @for (status of current.run.sources; track status.sourceId) {
            <li data-testid="source-status" class="text-sm">
              <span class="font-semibold text-fg">{{ status.sourceName }}:</span>
              <span
                [class]="
                  status.state === 'Failed' || status.state === 'Limited'
                    ? 'text-warning-ink'
                    : 'text-fg-secondary'
                "
              >
                {{ statusLabel(status, current.run.startedAt) }}
              </span>
            </li>
          }
        </ul>

        <div class="flex flex-wrap items-center gap-2">
          <span class="text-fg-secondary">Ordenar por</span>
          <button
            mat-stroked-button
            type="button"
            data-testid="sort-score"
            [attr.aria-pressed]="sortBy() === 'score'"
            [class.!bg-primary-soft]="sortBy() === 'score'"
            (click)="sortBy.set('score')"
          >
            Puntaje
          </button>
          <button
            mat-stroked-button
            type="button"
            data-testid="sort-first-seen"
            [attr.aria-pressed]="sortBy() === 'firstSeen'"
            [class.!bg-primary-soft]="sortBy() === 'firstSeen'"
            (click)="sortBy.set('firstSeen')"
          >
            Primera vez vista
          </button>
          <mat-checkbox
            data-testid="only-new"
            [checked]="onlyNew()"
            (change)="onlyNew.set($event.checked)"
          >
            Solo nuevas
          </mat-checkbox>
          <a mat-button routerLink="/hidden" data-testid="hidden-link" class="ml-auto"
            >Ocultas y bloqueadas</a
          >
        </div>

        @if (blockedNotice(); as notice) {
          <p
            data-testid="blocked-notice"
            role="status"
            class="rounded-md bg-info/15 p-3 text-info-ink"
          >
            {{ notice }}
          </p>
        }

        @if (visible().length === 0) {
          <p class="text-fg-secondary">No hay ofertas que mostrar.</p>
        }

        <ol class="flex flex-col gap-3">
          @for (item of visible(); track item.groupId) {
            @let main = item.postings[0];
            <li>
              <mat-card appearance="outlined" data-testid="result-card">
                <mat-card-content class="flex flex-col gap-2 pt-4">
                  <div class="flex flex-wrap items-start justify-between gap-2">
                    <div>
                      <h3 class="text-lg font-semibold text-fg">{{ main.title }}</h3>
                      <p class="text-fg-secondary">
                        {{ main.company }} · {{ mode(main.mode) }} · {{ place(main) }}
                      </p>
                    </div>
                    <div class="flex flex-wrap items-center gap-2">
                      @if (item.application; as applied) {
                        <a
                          data-testid="applied-badge"
                          class="rounded-full bg-success/15 px-2 text-sm text-success-ink hover:underline"
                          [routerLink]="['/applications', applied.id]"
                          >{{ badge(applied.status) }}</a
                        >
                      }
                      @if (item.hidden) {
                        <span
                          data-testid="mark-hidden"
                          class="rounded-full bg-surface-muted px-2 text-sm text-fg"
                          >Oculta</span
                        >
                      }
                      @if (item.companyBlocked) {
                        <span
                          data-testid="mark-blocked"
                          class="rounded-full bg-surface-muted px-2 text-sm text-fg"
                          >Empresa bloqueada</span
                        >
                      }
                      @if (item.closed) {
                        <span
                          data-testid="mark-closed"
                          class="rounded-full bg-warning/15 px-2 text-sm text-warning-ink"
                          >Cerrada</span
                        >
                      }
                      @if (item.isNew) {
                        <span class="rounded-full bg-accent-soft px-2 text-sm text-accent-ink"
                          >Nueva</span
                        >
                      }
                      @if (!item.eligibilityConfirmed) {
                        <span class="rounded-full bg-warning/15 px-2 text-sm text-warning-ink">
                          Elegibilidad sin confirmar
                        </span>
                      }
                      <span
                        data-testid="score"
                        class="rounded-md bg-primary-soft px-2 font-semibold text-fg"
                      >
                        {{ item.score }}
                      </span>
                    </div>
                  </div>

                  <details>
                    <summary class="cursor-pointer text-sm text-fg-secondary">
                      Por qué este puntaje
                    </summary>
                    @if (item.factors.length === 0) {
                      <p data-testid="factors-retired" class="pt-1 text-sm text-fg-secondary">
                        La explicación se retiró junto con la oferta de origen, por los términos de
                        la fuente. El puntaje es el que tuvo en esta búsqueda.
                      </p>
                    }
                    <ul class="pt-1 text-sm">
                      @for (factor of item.factors; track factor.key) {
                        <li
                          data-testid="score-factor"
                          [class.text-fg-secondary]="factor.points === 0"
                        >
                          +{{ factor.points }} {{ factor.detail }}
                        </li>
                      }
                    </ul>
                  </details>

                  <ul class="flex flex-col gap-1">
                    @for (posting of item.postings; track posting.sourceId + posting.externalId) {
                      <li class="flex flex-wrap items-baseline gap-2">
                        <a
                          mat-stroked-button
                          data-testid="apply-link"
                          [href]="posting.applyUrl"
                          target="_blank"
                          rel="noopener noreferrer"
                        >
                          Aplicar en {{ posting.sourceName }} ↗
                        </a>
                        @if (!item.application) {
                          <button
                            mat-button
                            type="button"
                            data-testid="mark-applied"
                            [disabled]="applications.saving()"
                            (click)="mark(item, posting)"
                          >
                            Marcar como postulada
                          </button>
                        }
                        @if (!same(posting, main)) {
                          <span class="text-sm text-fg-secondary"
                            >{{ posting.title }} · {{ posting.company }}</span
                          >
                        }
                      </li>
                    }
                  </ul>

                  <div class="flex flex-wrap gap-2">
                    @if (!item.application && !item.hidden) {
                      <button
                        mat-button
                        type="button"
                        data-testid="hide"
                        [disabled]="exclusions.saving()"
                        (click)="startExcluding(item, 'hide')"
                      >
                        Ocultar
                      </button>
                    }
                    @if (!item.companyBlocked) {
                      <button
                        mat-button
                        type="button"
                        data-testid="block"
                        [disabled]="exclusions.saving()"
                        (click)="startExcluding(item, 'block')"
                      >
                        Bloquear empresa
                      </button>
                    }
                  </div>

                  @if (excluding(); as x) {
                    @if (x.groupId === item.groupId) {
                      <form
                        data-testid="exclude-form"
                        class="flex flex-col gap-2 rounded-md border border-border p-3"
                        (submit)="$event.preventDefault(); exclude()"
                      >
                        @if (x.kind === 'hide') {
                          <p class="text-sm text-fg-secondary">
                            No volverá a aparecer en tus búsquedas, en ningún perfil. Puedes
                            deshacerlo en "Ocultas y bloqueadas".
                          </p>
                          <label class="flex flex-col text-sm text-fg-secondary"
                            >Motivo (opcional)
                            <input
                              data-testid="hide-reason"
                              maxlength="500"
                              class="rounded-md border border-border bg-surface p-1 text-fg"
                              [value]="x.reason"
                              (input)="excluding.set({ ...x, reason: $any($event.target).value })"
                            />
                          </label>
                        } @else {
                          <p class="text-sm text-fg-secondary">
                            Ninguna oferta de {{ x.company }} volverá a aparecer en tus búsquedas.
                            Tus postulaciones no cambian. Puedes deshacerlo en "Ocultas y
                            bloqueadas".
                          </p>
                        }
                        <div class="flex gap-2">
                          <button
                            mat-flat-button
                            type="submit"
                            data-testid="exclude-confirm"
                            [disabled]="exclusions.saving()"
                          >
                            {{ x.kind === 'hide' ? 'Ocultar oferta' : 'Bloquear ' + x.company }}
                          </button>
                          <button mat-button type="button" (click)="excluding.set(null)">
                            Cancelar
                          </button>
                        </div>
                      </form>
                    }
                  }

                  @if (confirming(); as c) {
                    @if (c.groupId === item.groupId) {
                      <form
                        data-testid="confirm-applied"
                        class="flex flex-col gap-2 rounded-md border border-border p-3"
                        (submit)="$event.preventDefault(); confirm()"
                      >
                        <p class="text-sm text-fg-secondary">
                          {{ c.posting.sourceName }} no permite guardar sus ofertas más de 24 h:
                          confirma o corrige el título y la empresa, que quedan como dato tuyo.
                        </p>
                        <label class="flex flex-col text-sm text-fg-secondary"
                          >Título
                          <input
                            data-testid="confirm-title"
                            class="rounded-md border border-border bg-surface p-1 text-fg"
                            [value]="c.title"
                            (input)="edit({ title: $any($event.target).value })"
                          />
                        </label>
                        <label class="flex flex-col text-sm text-fg-secondary"
                          >Empresa
                          <input
                            data-testid="confirm-company"
                            class="rounded-md border border-border bg-surface p-1 text-fg"
                            [value]="c.company"
                            (input)="edit({ company: $any($event.target).value })"
                          />
                        </label>
                        @for (message of confirmErrors(); track message) {
                          <p
                            data-testid="confirm-error"
                            role="alert"
                            class="text-sm text-error-ink"
                          >
                            {{ message }}
                          </p>
                        }
                        <div class="flex gap-2">
                          <button
                            mat-flat-button
                            type="submit"
                            data-testid="confirm-applied-save"
                            [disabled]="
                              !c.title.trim() || !c.company.trim() || applications.saving()
                            "
                          >
                            Confirmar postulación
                          </button>
                          <button mat-button type="button" (click)="confirming.set(null)">
                            Cancelar
                          </button>
                        </div>
                      </form>
                    }
                  }
                  <app-analysis-panel
                    [groupId]="item.groupId"
                    [profileId]="id()"
                    [currentProfileVersion]="store.current()?.run?.profileVersion ?? null"
                    data-testid="analysis-panel"
                  />
                </mat-card-content>
              </mat-card>
            </li>
          }
        </ol>
      } @else if (store.loading()) {
        <p class="text-fg-secondary">Cargando resultados…</p>
      }

      @if (store.runs().length > 0) {
        <h3 class="text-xl font-semibold text-fg">Ejecuciones</h3>
        <ol class="flex flex-col gap-1">
          @for (run of store.runs(); track run.id) {
            <li>
              <a
                data-testid="run-link"
                class="text-primary hover:underline"
                [class.font-semibold]="run.id === runId()"
                [routerLink]="['/profiles', id(), 'runs', run.id]"
              >
                {{ run.startedAt | date: 'medium' }} · versión {{ run.profileVersion }} ·
                {{ run.total }} ofertas, {{ run.new }} nuevas
              </a>
            </li>
          }
        </ol>
      }
    </section>
  `,
})
export class RunResultsPage {
  readonly id = input.required<string>();
  readonly runId = input.required<string>();

  protected readonly store = inject(SearchRunsStore);
  protected readonly applications = inject(ApplicationsStore);
  protected readonly confirming = signal<Confirming | null>(null);
  protected readonly exclusions = inject(ExclusionsStore);
  protected readonly excluding = signal<Excluding | null>(null);
  /** Tras bloquear: cuántas postulaciones tiene la empresa, que no cambian (JOB-012). */
  protected readonly blockedNotice = signal<string | null>(null);
  protected readonly badge = appliedBadge;

  /** Errores de validación de la API al confirmar título y empresa (APP-007). */
  protected readonly confirmErrors = computed(() =>
    Object.values(this.applications.fieldErrors() ?? {}).flat(),
  );
  private readonly locale = inject(LOCALE_ID);
  protected readonly sortBy = signal<SortBy>('score');
  protected readonly onlyNew = signal(false);
  protected readonly mode = modeLabel;
  protected readonly place = placeLabel;
  protected readonly same = sameOffer;

  /** Filtro "solo nuevas" y orden (JOB-009); la API ya las entrega por puntaje. */
  protected readonly visible = computed<RunResultItem[]>(() => {
    const results = (this.store.current()?.results ?? []).filter((r) => !this.onlyNew() || r.isNew);
    return this.sortBy() === 'firstSeen'
      ? [...results].sort((a, b) => Date.parse(b.firstSeenAt) - Date.parse(a.firstSeenAt))
      : [...results].sort((a, b) => b.score - a.score);
  });

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => void this.store.loadRuns(id));
    });
    effect(() => {
      const runId = this.runId();
      untracked(() => void this.store.loadRun(runId));
    });
  }

  /**
   * "Marcar como postulada" (APP-001). De una fuente con antigüedad máxima primero se confirman título
   * y empresa (APP-007); de las demás se guarda la oferta tal cual.
   */
  protected mark(item: RunResultItem, posting: PostingLink): void {
    this.applications.clearErrors();
    if (posting.contentExpires) {
      this.confirming.set({
        groupId: item.groupId,
        posting,
        title: posting.title,
        company: posting.company,
      });
      return;
    }
    void this.save(item.groupId, posting, null, null);
  }

  protected startExcluding(item: RunResultItem, kind: Excluding['kind']): void {
    this.exclusions.clearError();
    this.confirming.set(null);
    this.excluding.set({
      groupId: item.groupId,
      kind,
      company: item.postings[0].company,
      reason: '',
    });
  }

  /** Oculta (JOB-013) o bloquea (JOB-012); la ejecución se relee para mostrar las marcas (JOB-014). */
  protected async exclude(): Promise<void> {
    const x = this.excluding();
    if (!x) return;
    if (x.kind === 'hide') {
      if (!(await this.exclusions.hide(x.groupId, x.reason.trim() || null))) return;
      this.blockedNotice.set(null);
    } else {
      const blocked = await this.exclusions.block(x.company);
      if (!blocked) return;
      this.blockedNotice.set(blockedNotice(blocked.companyName, blocked.applications));
    }
    this.excluding.set(null);
    await this.store.refreshRun();
  }

  protected edit(change: Partial<Pick<Confirming, 'title' | 'company'>>): void {
    const current = this.confirming();
    if (current) this.confirming.set({ ...current, ...change });
  }

  protected async confirm(): Promise<void> {
    const c = this.confirming();
    if (!c) return;
    if (await this.save(c.groupId, c.posting, c.title.trim(), c.company.trim())) {
      this.confirming.set(null);
    }
  }

  private async save(
    groupId: string,
    posting: PostingLink,
    title: string | null,
    company: string | null,
  ): Promise<boolean> {
    const created = await this.applications.markApplied({
      runId: this.runId(),
      groupId,
      sourceId: posting.sourceId,
      externalId: posting.externalId,
      title,
      company,
    });
    if (!created) return false;
    this.store.setApplication(groupId, { id: created.summary.id, status: created.summary.status });
    return true;
  }

  protected statusLabel(status: SourceRunStatus, startedAt: string): string {
    const until = status.limitedUntil
      ? formatDate(status.limitedUntil, 'short', this.locale)
      : null;
    return sourceStatusLabel(status, startedAt, until);
  }
}

/** Aviso tras bloquear una empresa (JOB-012): sus postulaciones nunca cambian. */
export function blockedNotice(company: string, applications: number): string {
  const base = `Bloqueaste a ${company}: sus ofertas no aparecerán en tus próximas búsquedas.`;
  if (applications === 0) return base;
  const count = applications === 1 ? 'una postulación' : `${applications} postulaciones`;
  return `${base} Tiene ${count}; no cambia${applications === 1 ? '' : 'n'}.`;
}
