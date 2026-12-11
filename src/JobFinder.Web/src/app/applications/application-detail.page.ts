import { DatePipe, formatDate } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  input,
  LOCALE_ID,
  signal,
  untracked,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { Router, RouterLink } from '@angular/router';
import { ApplicationStatus } from '@api/models/application-status';
import { ClosedNotice } from '@api/models/closed-notice';
import { AnalysisPanelComponent } from '../analyses/analysis-panel.component';
import { closedNotice, daysAgo, eventLabel, statusLabel } from './application-text';
import { ApplicationsStore } from './applications.store';

/**
 * Detalle de una postulación: lo guardado de la oferta o el aviso de contenido retirado (APP-007),
 * historial (APP-004) y acciones; eliminar pide confirmación en la página (APP-006).
 */
@Component({
  selector: 'app-application-detail-page',
  imports: [RouterLink, DatePipe, MatButtonModule, AnalysisPanelComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="flex flex-col gap-4">
      <a mat-button routerLink="/applications" class="self-start">← Postulaciones</a>

      @if (store.error(); as error) {
        <p role="alert" class="rounded-md bg-error/10 p-3 text-error-ink">{{ error }}</p>
      }

      @if (store.current(); as a) {
        <div class="flex flex-wrap items-start justify-between gap-2">
          <div>
            <h2 class="text-2xl font-semibold text-fg">{{ a.summary.title }}</h2>
            <p class="text-fg-secondary">
              {{ a.summary.company }}
              @if (a.summary.sourceName) {
                · {{ a.summary.sourceName }}
              }
              · postulada {{ a.summary.appliedAt | date: 'mediumDate' }}
            </p>
          </div>
          <div class="flex flex-wrap items-center gap-2 text-sm">
            <span data-testid="status" class="rounded-full bg-primary-soft px-2 text-fg">{{
              label(a.summary.status)
            }}</span>
            @if (a.summary.stale) {
              <span class="rounded-full bg-warning/15 px-2 text-warning-ink">Sin respuesta</span>
            }
            @if (a.summary.archived) {
              <span class="rounded-full bg-warning/15 px-2 text-warning-ink">Archivada</span>
            }
          </div>
        </div>

        @if (a.summary.closed; as closed) {
          <p
            data-testid="closed-notice"
            role="status"
            class="rounded-md bg-info/15 p-3 text-info-ink"
          >
            {{ closedText(closed) }} Tu postulación no cambia: su estado lo decides tú.
          </p>
        }

        <dl class="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
          @if (a.applyUrl) {
            <dt class="text-fg-secondary">Enlace</dt>
            <dd>
              <a
                class="text-primary hover:underline"
                [href]="a.applyUrl"
                target="_blank"
                rel="noopener noreferrer"
                >{{ a.applyUrl }} ↗</a
              >
            </dd>
          }
          @if (a.profileName) {
            <dt class="text-fg-secondary">Perfil</dt>
            <dd>
              <a
                class="text-primary hover:underline"
                [routerLink]="['/profiles', a.summary.profileId]"
                >{{ a.profileName }}</a
              >
              @if (a.profileVersion) {
                · versión {{ a.profileVersion }}
              }
            </dd>
          }
          <dt class="text-fg-secondary">CV</dt>
          <dd>{{ a.cvLabel ?? 'Sin etiqueta' }}</dd>
          <dt class="text-fg-secondary">Último cambio</dt>
          <dd>
            {{ ago(a.summary.daysSinceActivity) }} ("Sin respuesta" a los {{ a.staleAfterDays }})
          </dd>
        </dl>

        @if (a.contentNotice) {
          <p data-testid="content-notice" class="rounded-md bg-warning/15 p-3 text-warning-ink">
            {{ a.contentNotice }}
          </p>
        } @else if (a.content; as c) {
          <div data-testid="content" class="rounded-md border border-border bg-surface p-3">
            @if (c.description) {
              <p class="whitespace-pre-line text-fg">{{ c.description }}</p>
            }
            @if (c.salary; as s) {
              <p class="pt-2 text-sm text-fg-secondary">
                Salario: {{ s.min ?? '?' }}–{{ s.max ?? '?' }} {{ s.currency }}
              </p>
            }
          </div>
        }

        @if (a.groupId && a.summary.profileId) {
          <div class="rounded-md border border-border bg-surface p-3">
            <h3 class="text-sm font-semibold text-fg-secondary">Análisis con tu agente</h3>
            <app-analysis-panel
              [groupId]="a.groupId"
              [profileId]="a.summary.profileId"
              data-testid="analysis-panel"
            />
          </div>
        }

        <div class="flex flex-col gap-2 rounded-md border border-border bg-surface p-3">
          @if (a.nextStatuses.length > 0) {
            <div class="flex flex-wrap items-center gap-2">
              <label class="flex items-center gap-2 text-fg-secondary">
                Nuevo estado
                <select
                  data-testid="next-status"
                  class="rounded-md border border-border bg-surface p-1 text-fg"
                  (change)="nextStatus.set($any($event.target).value || null)"
                >
                  <option value="">Elige…</option>
                  @for (s of a.nextStatuses; track s) {
                    <option [value]="s">{{ label(s) }}</option>
                  }
                </select>
              </label>
              <button
                mat-stroked-button
                type="button"
                data-testid="change-status"
                [disabled]="!nextStatus() || store.saving()"
                (click)="changeStatus(a.summary.id)"
              >
                Cambiar estado
              </button>
            </div>
          }
          @if (a.canReopen) {
            <button
              mat-stroked-button
              type="button"
              class="self-start"
              data-testid="reopen"
              (click)="store.reopen(a.summary.id)"
            >
              Reabrir
            </button>
          }
          <label class="flex flex-col gap-1 text-fg-secondary">
            Nota (se guarda con fecha; con un cambio de estado, va en ese cambio)
            <textarea
              data-testid="note"
              rows="2"
              class="rounded-md border border-border bg-surface p-2 text-fg"
              [value]="note()"
              (input)="note.set($any($event.target).value)"
            ></textarea>
          </label>
          <button
            mat-stroked-button
            type="button"
            class="self-start"
            data-testid="add-note"
            [disabled]="!note().trim() || store.saving()"
            (click)="addNote(a.summary.id)"
          >
            Agregar nota
          </button>
        </div>

        <h3 class="text-xl font-semibold text-fg">Historial</h3>
        <ol class="flex flex-col gap-1 text-sm">
          @for (e of a.events; track e.id) {
            <li data-testid="event">
              <span class="text-fg-secondary">{{ e.at | date: 'medium' }}</span> ·
              {{ eventText(e) }}
              @if (e.note) {
                — {{ e.note }}
              }
            </li>
          }
        </ol>

        <div class="flex flex-wrap gap-2">
          <button
            mat-stroked-button
            type="button"
            data-testid="archive"
            (click)="store.setArchived(a.summary.id, !a.summary.archived)"
          >
            {{ a.summary.archived ? 'Desarchivar' : 'Archivar' }}
          </button>
          @if (!confirmingDelete()) {
            <button
              mat-stroked-button
              type="button"
              data-testid="delete"
              (click)="confirmingDelete.set(true)"
            >
              Eliminar
            </button>
          }
        </div>
        @if (confirmingDelete()) {
          <div
            data-testid="delete-confirmation"
            role="alertdialog"
            aria-label="Confirmar eliminación"
            class="flex flex-col gap-2 rounded-md bg-error/10 p-3 text-error-ink"
          >
            <p>
              Se borrará para siempre esta postulación con su historial y lo guardado de la oferta.
              No se puede deshacer. Si solo quieres sacarla de la lista, archívala.
            </p>
            <div class="flex flex-wrap gap-2">
              <button
                mat-flat-button
                class="button-danger"
                type="button"
                data-testid="confirm-delete"
                (click)="remove(a.summary.id)"
              >
                Sí, eliminar definitivamente
              </button>
              <button mat-button type="button" (click)="confirmingDelete.set(false)">
                Cancelar
              </button>
            </div>
          </div>
        }
      } @else if (store.loading()) {
        <p class="text-fg-secondary">Cargando postulación…</p>
      }
    </section>
  `,
})
export class ApplicationDetailPage {
  readonly id = input.required<string>();

  protected readonly store = inject(ApplicationsStore);
  private readonly router = inject(Router);
  protected readonly label = statusLabel;
  protected readonly ago = daysAgo;
  private readonly locale = inject(LOCALE_ID);
  protected closedText(closed: ClosedNotice): string {
    return closedNotice(closed, (date) => formatDate(date, 'mediumDate', this.locale));
  }
  protected readonly eventText = eventLabel;
  protected readonly nextStatus = signal<ApplicationStatus | null>(null);
  protected readonly note = signal('');
  protected readonly confirmingDelete = signal(false);

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => {
        this.store.clearErrors();
        void this.store.loadOne(id);
      });
    });
  }

  protected async changeStatus(id: string): Promise<void> {
    const status = this.nextStatus();
    if (!status) return;
    if (await this.store.changeStatus(id, status, this.note().trim() || null)) {
      this.nextStatus.set(null);
      this.note.set('');
    }
  }

  protected async addNote(id: string): Promise<void> {
    if (await this.store.addNote(id, this.note().trim())) this.note.set('');
  }

  protected async remove(id: string): Promise<void> {
    if (await this.store.remove(id)) await this.router.navigateByUrl('/applications');
  }
}
