import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, OnInit } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { ExclusionsStore } from './exclusions.store';

/**
 * Ofertas ocultas y empresas bloqueadas (JOB-014): se ven con fecha y motivo y se deshacen. Lo
 * deshecho vuelve a aparecer desde la siguiente búsqueda.
 */
@Component({
  selector: 'app-exclusions-page',
  imports: [DatePipe, MatButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="flex flex-col gap-6">
      <div>
        <h2 class="text-2xl font-semibold text-fg">Ocultas y bloqueadas</h2>
        <p class="text-fg-secondary">
          No aparecen en tus búsquedas, en ningún perfil. Al deshacerlo vuelven desde la siguiente
          búsqueda. Tus postulaciones nunca cambian por esto.
        </p>
      </div>

      @if (store.error(); as error) {
        <p role="alert" class="rounded-md bg-error/10 p-3 text-error-ink">{{ error }}</p>
      }

      <div class="flex flex-col gap-2">
        <h3 class="text-xl font-semibold text-fg">Empresas bloqueadas</h3>
        @for (company of store.blocked(); track company.id) {
          <div
            data-testid="blocked-row"
            class="flex flex-wrap items-center justify-between gap-2 rounded-md border border-border bg-surface p-3"
          >
            <div>
              <p class="font-semibold text-fg">{{ company.companyName }}</p>
              <p class="text-sm text-fg-secondary">
                Desde {{ company.createdAt | date: 'mediumDate' }}
                @if (company.applications > 0) {
                  ·
                  {{
                    company.applications === 1
                      ? '1 postulación'
                      : company.applications + ' postulaciones'
                  }}
                }
              </p>
            </div>
            <button
              mat-stroked-button
              type="button"
              data-testid="unblock"
              [disabled]="store.saving()"
              (click)="store.unblock(company.id)"
            >
              Desbloquear
            </button>
          </div>
        } @empty {
          <p class="text-fg-secondary">No has bloqueado ninguna empresa.</p>
        }
      </div>

      <div class="flex flex-col gap-2">
        <h3 class="text-xl font-semibold text-fg">Ofertas ocultas</h3>
        @for (offer of store.hidden(); track offer.groupId) {
          <div
            data-testid="hidden-row"
            class="flex flex-wrap items-center justify-between gap-2 rounded-md border border-border bg-surface p-3"
          >
            <div>
              @if (offer.title) {
                <p class="font-semibold text-fg">{{ offer.title }}</p>
                <p class="text-sm text-fg-secondary">
                  {{ offer.company }} · {{ offer.sources.join(', ') }}
                </p>
              } @else {
                <p class="text-fg-secondary">
                  Oferta que su fuente ya no publica (su contenido se retiró).
                </p>
              }
              <p class="text-sm text-fg-secondary">
                Oculta el {{ offer.createdAt | date: 'mediumDate' }}
                @if (offer.reason) {
                  · {{ offer.reason }}
                }
              </p>
            </div>
            <button
              mat-stroked-button
              type="button"
              data-testid="unhide"
              [disabled]="store.saving()"
              (click)="store.unhide(offer.groupId)"
            >
              Volver a mostrar
            </button>
          </div>
        } @empty {
          <p class="text-fg-secondary">No has ocultado ninguna oferta.</p>
        }
      </div>
    </section>
  `,
})
export class ExclusionsPage implements OnInit {
  protected readonly store = inject(ExclusionsStore);

  ngOnInit(): void {
    void this.store.load();
  }
}
