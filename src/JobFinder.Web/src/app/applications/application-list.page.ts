import { DatePipe, formatDate } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, LOCALE_ID } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { ApplicationStatus } from '@api/models/application-status';
import { ClosedNotice } from '@api/models/closed-notice';
import { ProfilesStore } from '../profiles/profiles.store';
import { ALL_STATUSES, closedNotice, daysAgo, statusLabel } from './application-text';
import { ApplicationsStore } from './applications.store';

/** Postulaciones por último cambio, con filtros y la marca "Sin respuesta" (APP-003, APP-005). */
@Component({
  selector: 'app-application-list-page',
  imports: [RouterLink, DatePipe, MatButtonModule, MatCheckboxModule, MatProgressBarModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="flex flex-col gap-4">
      <div class="flex flex-wrap items-center justify-between gap-4">
        <h2 class="text-2xl font-semibold text-fg">Postulaciones</h2>
        <a mat-flat-button routerLink="/applications/new" data-testid="new-application"
          >Nueva postulación</a
        >
      </div>

      <div class="flex flex-wrap items-center gap-4">
        <label class="flex items-center gap-2 text-fg-secondary">
          Estado
          <select
            data-testid="filter-status"
            class="rounded-md border border-border bg-surface p-1 text-fg"
            [value]="store.filters().status ?? ''"
            (change)="setStatus($any($event.target).value)"
          >
            <option value="">Todos</option>
            @for (status of statuses; track status) {
              <option [value]="status">{{ label(status) }}</option>
            }
          </select>
        </label>
        <label class="flex items-center gap-2 text-fg-secondary">
          Perfil
          <select
            data-testid="filter-profile"
            class="rounded-md border border-border bg-surface p-1 text-fg"
            [value]="store.filters().profileId ?? ''"
            (change)="store.setFilters({ profileId: $any($event.target).value || null })"
          >
            <option value="">Todos</option>
            @for (profile of profiles.profiles(); track profile.id) {
              <option [value]="profile.id">{{ profile.name }}</option>
            }
          </select>
        </label>
        <mat-checkbox
          data-testid="filter-stale"
          [checked]="store.filters().stale"
          (change)="store.setFilters({ stale: $event.checked })"
          >Sin respuesta</mat-checkbox
        >
        <mat-checkbox
          data-testid="filter-archived"
          [checked]="store.filters().archived"
          (change)="store.setFilters({ archived: $event.checked })"
          >Archivadas</mat-checkbox
        >
      </div>

      @if (store.error(); as error) {
        <p role="alert" class="rounded-md bg-error/10 p-3 text-error-ink">{{ error }}</p>
      }
      @if (store.loading()) {
        <mat-progress-bar mode="indeterminate" aria-label="Cargando postulaciones" />
      }

      <ul class="flex flex-col gap-2">
        @for (a of store.applications(); track a.id) {
          <li
            data-testid="application-row"
            class="flex flex-wrap items-center justify-between gap-3 rounded-md border border-border bg-surface p-3"
          >
            <div>
              <a
                [routerLink]="['/applications', a.id]"
                class="font-semibold text-primary hover:underline"
                >{{ a.title }}</a
              >
              <p class="text-fg-secondary">
                {{ a.company }}
                @if (a.sourceName) {
                  · {{ a.sourceName }}
                }
                · postulada {{ a.appliedAt | date: 'mediumDate' }}
              </p>
            </div>
            <div class="flex flex-wrap items-center gap-2 text-sm">
              <span class="rounded-full bg-primary-soft px-2 text-fg">{{ label(a.status) }}</span>
              @if (a.stale) {
                <span
                  data-testid="stale-badge"
                  class="rounded-full bg-warning/15 px-2 text-warning-ink"
                  >Sin respuesta</span
                >
              }
              <span class="text-fg-secondary">{{ ago(a.daysSinceActivity) }}</span>
            </div>
            @if (a.closed; as closed) {
              <p data-testid="closed-notice" class="w-full text-sm text-fg-secondary">
                {{ closedText(closed) }}
              </p>
            }
          </li>
        } @empty {
          @if (!store.loading()) {
            <li data-testid="empty" class="text-fg-secondary">
              No hay postulaciones con estos filtros.
            </li>
          }
        }
      </ul>
    </section>
  `,
})
export class ApplicationListPage {
  protected readonly store = inject(ApplicationsStore);
  protected readonly profiles = inject(ProfilesStore);
  protected readonly statuses = ALL_STATUSES;
  protected readonly label = statusLabel;
  protected readonly ago = daysAgo;
  private readonly locale = inject(LOCALE_ID);
  protected closedText(closed: ClosedNotice): string {
    return closedNotice(closed, (d) => formatDate(d, 'mediumDate', this.locale));
  }

  constructor() {
    this.store.clearErrors();
    void this.store.load();
    void this.profiles.loadProfiles();
  }

  protected setStatus(value: string): void {
    void this.store.setFilters({ status: (value || null) as ApplicationStatus | null });
  }
}
