import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ProfileDefinition } from '@api/models/profile-definition';
import { SourceInfo } from '@api/models/source-info';
import {
  countryName,
  LANGUAGES,
  REGIONS,
  SALARY_PERIODS,
  SENIORITIES,
  WORK_MODES,
} from './profile-catalogs';

interface Row {
  label: string;
  value: string;
}

/** Definición de perfil en solo lectura: resumen del wizard y detalle del perfil. */
@Component({
  selector: 'app-profile-view',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dl class="grid grid-cols-1 gap-x-6 gap-y-2 sm:grid-cols-[max-content_1fr]">
      @for (row of rows(); track row.label) {
        <dt class="font-medium text-fg-secondary">{{ row.label }}</dt>
        <dd class="text-fg">{{ row.value }}</dd>
      }
    </dl>
  `,
})
export class ProfileView {
  readonly definition = input.required<ProfileDefinition>();
  readonly sources = input<SourceInfo[]>([]);

  protected readonly rows = computed<Row[]>(() => {
    const d = this.definition();
    const sourceName = (id: string) => this.sources().find((s) => s.id === id)?.displayName ?? id;
    const salary = d.minSalary
      ? `${d.minSalary.amount} ${d.minSalary.currency} ${label(SALARY_PERIODS, d.minSalary.period)}`
      : 'Sin mínimo';
    return [
      { label: 'Nombre', value: d.name || '—' },
      { label: 'CV asociado', value: d.cvLabel || '—' },
      { label: 'Palabras clave', value: list(d.keywords) },
      { label: 'Términos de título', value: list(d.titleTerms) },
      { label: 'Palabras a excluir', value: list(d.excludedTerms) },
      {
        label: 'Idiomas',
        value: list(
          d.languages?.map((l) => label(LANGUAGES, l)),
          'Cualquiera',
        ),
      },
      {
        label: 'Publicadas en',
        value: d.publishedWithinDays
          ? `los últimos ${d.publishedWithinDays} días`
          : 'Cualquier fecha',
      },
      {
        label: 'País de residencia',
        value: d.residenceCountry
          ? `${countryName(d.residenceCountry)} (${d.residenceCountry})`
          : '—',
      },
      {
        label: 'Regiones aceptadas',
        value: list(
          d.acceptedRegions?.map((r) => label(REGIONS, r)),
          'No filtra',
        ),
      },
      {
        label: 'Modalidad',
        value: list(
          d.workModes?.map((m) => label(WORK_MODES, m)),
          'Cualquiera',
        ),
      },
      {
        label: 'Seniority',
        value: list(
          d.seniorities?.map((s) => label(SENIORITIES, s)),
          'Cualquiera',
        ),
      },
      { label: 'Salario mínimo', value: salary },
      { label: 'Fuentes', value: list(d.sources?.map(sourceName), 'Todas') },
      { label: 'Días para "sin respuesta"', value: String(d.staleAfterDays ?? 21) },
    ];
  });
}

function list(values: readonly string[] | undefined | null, empty = '—'): string {
  return values && values.length > 0 ? values.join(', ') : empty;
}

function label(
  options: readonly { value: string; label: string }[],
  value: string | undefined,
): string {
  return options.find((o) => o.value === value)?.label ?? value ?? '';
}
