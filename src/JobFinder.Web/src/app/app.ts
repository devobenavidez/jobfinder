import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterOutlet } from '@angular/router';
import { HealthState } from './api/generated/models/health-state';
import { HealthStore } from './health/health.store';
import { ThemeStore } from './shared/theme.store';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, MatButtonModule, MatCardModule, MatProgressBarModule],
  templateUrl: './app.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  protected readonly health = inject(HealthStore);
  protected readonly theme = inject(ThemeStore);

  /** Clases de la insignia de estado (tokens Selrole vía Tailwind). */
  protected badge(state: HealthState): string {
    const base = 'inline-block rounded-full px-3 py-0.5 text-sm font-semibold';
    switch (state) {
      case 'Healthy':
        return `${base} bg-success/15 text-success`;
      case 'Degraded':
        return `${base} bg-warning/15 text-warning`;
      default:
        return `${base} bg-error/15 text-error`;
    }
  }
}
