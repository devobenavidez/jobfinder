import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { HealthState } from '@api/models/health-state';
import { HealthStore } from '../health/health.store';

/** Inicio: estado del sistema (antes vivía en el shell). */
@Component({
  selector: 'app-home-page',
  imports: [MatCardModule, MatProgressBarModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <mat-card appearance="outlined">
      <mat-card-header>
        <mat-card-title>Estado del sistema</mat-card-title>
      </mat-card-header>
      <mat-card-content class="pt-4">
        @if (health.loading()) {
          <mat-progress-bar mode="indeterminate" aria-label="Consultando la API" />
        } @else if (health.error(); as error) {
          <p data-testid="health-error" class="text-error-ink" role="alert">{{ error }}</p>
        } @else if (health.health(); as h) {
          <dl class="grid grid-cols-[max-content_1fr] items-center gap-x-4 gap-y-2">
            <dt>API</dt>
            <dd data-testid="health-status">
              <span [class]="badge(h.status)">{{ h.status }}</span>
            </dd>
            <dt>Base de datos</dt>
            <dd data-testid="health-database">
              <span [class]="badge(h.database)">{{ h.database }}</span>
            </dd>
          </dl>
        }
      </mat-card-content>
    </mat-card>
  `,
})
export class HomePage {
  protected readonly health = inject(HealthStore);

  /** Clases de la insignia de estado (tokens Selrole vía Tailwind). */
  protected badge(state: HealthState): string {
    const base = 'inline-block rounded-full px-3 py-0.5 text-sm font-semibold';
    switch (state) {
      case 'Healthy':
        return `${base} bg-success/15 text-success-ink`;
      case 'Degraded':
        return `${base} bg-warning/15 text-warning-ink`;
      default:
        return `${base} bg-error/15 text-error-ink`;
    }
  }
}
