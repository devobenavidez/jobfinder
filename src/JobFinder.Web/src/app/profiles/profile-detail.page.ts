import { DatePipe } from '@angular/common';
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
import { MatCardModule } from '@angular/material/card';
import { Router, RouterLink } from '@angular/router';
import { ProfileDetail } from '@api/models/profile-detail';
import { ProfileVersionItem } from '@api/models/profile-version-item';
import { SearchRunsStore } from '../searches/search-runs.store';
import { FIELD_LABELS } from './profile-catalogs';
import { ProfileView } from './profile-view';
import { ProfilesStore } from './profiles.store';

/** Perfil con su versión vigente y el historial de solo lectura (PRF-007). */
@Component({
  selector: 'app-profile-detail-page',
  imports: [RouterLink, DatePipe, MatButtonModule, MatCardModule, ProfileView],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="flex flex-col gap-4">
      <a mat-button routerLink="/profiles" class="self-start">← Perfiles</a>

      @if (searches.error(); as error) {
        <p
          data-testid="search-error"
          role="alert"
          class="rounded-md bg-error/10 p-3 text-error-ink"
        >
          {{ error }}
        </p>
      }

      @if (store.error(); as error) {
        <p
          data-testid="detail-error"
          role="alert"
          class="rounded-md bg-error/10 p-3 text-error-ink"
        >
          {{ error }}
        </p>
      }

      @if (profile(); as p) {
        <div class="flex flex-wrap items-center justify-between gap-4">
          <div>
            <h2 class="text-2xl font-semibold text-fg">{{ p.definition.name }}</h2>
            <p class="text-fg-secondary">
              Versión {{ p.currentVersion }} · actualizado {{ p.updatedAt | date: 'medium' }}
              @if (p.archivedAt) {
                · <span class="rounded-full bg-warning/15 px-2 text-warning-ink">Archivado</span>
              }
            </p>
          </div>
          <div class="flex flex-wrap gap-2">
            @if (!p.archivedAt) {
              <button
                mat-flat-button
                type="button"
                data-testid="search"
                [disabled]="searches.running()"
                (click)="search(p)"
              >
                {{ searches.running() ? 'Buscando…' : 'Buscar' }}
              </button>
            }
            @if (searches.runs()[0]; as latest) {
              <a
                mat-stroked-button
                data-testid="latest-run"
                [routerLink]="['/profiles', p.id, 'runs', latest.id]"
              >
                Últimos resultados
              </a>
            }
            <a mat-stroked-button [routerLink]="['/profiles', p.id, 'edit']">Editar</a>
            <a
              mat-stroked-button
              data-testid="duplicate"
              routerLink="/profiles/new"
              [queryParams]="{ from: p.id }"
            >
              Duplicar
            </a>
            <button mat-stroked-button type="button" (click)="toggleArchived(p)">
              {{ p.archivedAt ? 'Desarchivar' : 'Archivar' }}
            </button>
          </div>
        </div>

        <mat-card appearance="outlined" data-testid="detail-current">
          <mat-card-content class="pt-4">
            <app-profile-view [definition]="p.definition" [sources]="store.sources()" />
          </mat-card-content>
        </mat-card>

        <h3 class="text-xl font-semibold text-fg">Versiones</h3>
        <ol class="flex flex-col gap-3">
          @for (version of newestFirst(); track version.number) {
            <li data-testid="version-item">
              <details class="rounded-md border border-border bg-surface p-3">
                <summary class="cursor-pointer">
                  <span class="font-semibold">Versión {{ version.number }}</span>
                  · {{ version.createdAt | date: 'medium' }} ·
                  <span class="text-fg-secondary">{{ changes(version) }}</span>
                </summary>
                <div class="pt-3">
                  <app-profile-view [definition]="version.definition" [sources]="store.sources()" />
                </div>
              </details>
            </li>
          }
        </ol>
      }
    </section>
  `,
})
export class ProfileDetailPage {
  readonly id = input.required<string>();

  protected readonly store = inject(ProfilesStore);
  protected readonly searches = inject(SearchRunsStore);
  private readonly router = inject(Router);
  protected readonly profile = signal<ProfileDetail | null>(null);
  private readonly versions = signal<ProfileVersionItem[]>([]);
  protected readonly newestFirst = computed(() =>
    [...this.versions()].sort((a, b) => b.number - a.number),
  );

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => void this.load(id));
    });
  }

  protected changes(version: ProfileVersionItem): string {
    return version.changedFields.length === 0
      ? 'Versión inicial'
      : `Cambió: ${version.changedFields.map((f) => FIELD_LABELS[f] ?? f).join(', ')}`;
  }

  /** Busca con la versión vigente y abre los resultados (JOB-001). */
  protected async search(profile: ProfileDetail): Promise<void> {
    const run = await this.searches.run(profile.id);
    if (run) {
      await this.router.navigate(['/profiles', profile.id, 'runs', run.run.id]);
    }
  }

  protected async toggleArchived(profile: ProfileDetail): Promise<void> {
    if (await this.store.setArchived(profile.id, profile.archivedAt == null)) {
      await this.load(profile.id);
    }
  }

  private async load(id: string): Promise<void> {
    void this.store.loadSources();
    void this.searches.loadRuns(id);
    const [profile, versions] = await Promise.all([
      this.store.getProfile(id),
      this.store.getVersions(id),
    ]);
    this.profile.set(profile);
    this.versions.set(versions);
  }
}
