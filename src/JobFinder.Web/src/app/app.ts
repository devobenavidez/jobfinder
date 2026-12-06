import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterOutlet } from '@angular/router';
import { HealthState } from './api/generated/models/health-state';
import { HealthStore } from './health/health.store';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, MatCardModule, MatProgressBarModule],
  templateUrl: './app.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  protected readonly health = inject(HealthStore);

  /** Clases de la insignia de estado (Tailwind). */
  protected badge(state: HealthState): string {
    const base = 'inline-block rounded-full px-3 py-0.5 text-sm font-semibold';
    switch (state) {
      case 'Healthy':
        return `${base} bg-green-100 text-green-800`;
      case 'Degraded':
        return `${base} bg-amber-100 text-amber-800`;
      default:
        return `${base} bg-red-100 text-red-800`;
    }
  }
}
