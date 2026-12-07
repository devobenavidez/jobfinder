import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { ProfilesStore } from './profiles.store';

/** Perfiles activos (y archivados, si se pide), con acciones por perfil (PRF-005, PRF-006). */
@Component({
  selector: 'app-profile-list-page',
  imports: [RouterLink, MatButtonModule, MatCheckboxModule, MatProgressBarModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="flex flex-col gap-4">
      <div class="flex flex-wrap items-center justify-between gap-4">
        <h2 class="text-2xl font-semibold text-fg">Perfiles de búsqueda</h2>
        <a mat-flat-button routerLink="/profiles/new" data-testid="new-profile">Nuevo perfil</a>
      </div>

      <mat-checkbox
        [checked]="store.includeArchived()"
        (change)="store.setIncludeArchived($event.checked)"
        data-testid="include-archived"
      >
        Ver también los archivados
      </mat-checkbox>

      @if (store.error(); as error) {
        <p data-testid="list-error" role="alert" class="rounded-md bg-error/10 p-3 text-error-ink">
          {{ error }}
        </p>
      }
      @if (store.loading()) {
        <mat-progress-bar mode="indeterminate" aria-label="Cargando perfiles" />
      }

      <ul class="flex flex-col gap-2">
        @for (profile of store.profiles(); track profile.id) {
          <li
            data-testid="profile-row"
            class="flex flex-wrap items-center justify-between gap-3 rounded-md border border-border bg-surface p-3"
          >
            <div>
              <a
                [routerLink]="['/profiles', profile.id]"
                class="font-semibold text-primary hover:underline"
              >
                {{ profile.name }}
              </a>
              <span class="text-fg-secondary"> · versión {{ profile.currentVersion }}</span>
              @if (profile.archived) {
                <span class="ml-2 rounded-full bg-warning/15 px-2 text-sm text-warning-ink"
                  >Archivado</span
                >
              }
            </div>
            <div class="flex flex-wrap gap-1">
              <a mat-button [routerLink]="['/profiles', profile.id, 'edit']">Editar</a>
              <a mat-button routerLink="/profiles/new" [queryParams]="{ from: profile.id }"
                >Duplicar</a
              >
              @if (profile.archived) {
                <button
                  mat-button
                  type="button"
                  data-testid="unarchive"
                  (click)="store.setArchived(profile.id, false)"
                >
                  Desarchivar
                </button>
              } @else {
                <button
                  mat-button
                  type="button"
                  data-testid="archive"
                  (click)="store.setArchived(profile.id, true)"
                >
                  Archivar
                </button>
              }
            </div>
          </li>
        } @empty {
          @if (!store.loading()) {
            <li data-testid="empty" class="text-fg-secondary">
              No hay perfiles {{ store.includeArchived() ? '' : 'activos ' }}todavía. Crea el
              primero con "Nuevo perfil".
            </li>
          }
        }
      </ul>
    </section>
  `,
})
export class ProfileListPage {
  protected readonly store = inject(ProfilesStore);

  constructor() {
    this.store.clearErrors();
    void this.store.loadProfiles();
  }
}
