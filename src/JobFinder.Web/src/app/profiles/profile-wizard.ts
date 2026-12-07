import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { StepperSelectionEvent } from '@angular/cdk/stepper';
import { MatStepperModule } from '@angular/material/stepper';
import { ProfileCatalog } from '@api/models/profile-catalog';
import { ProfileDefinition } from '@api/models/profile-definition';
import { SourceInfo } from '@api/models/source-info';
import { merge, scan } from 'rxjs';
import {
  countryOptions,
  FIELD_LABELS,
  LANGUAGES,
  regionOptions,
  SALARY_PERIODS,
  SENIORITIES,
  WORK_MODES,
} from './profile-catalogs';
import { buildProfileForm, formProblems, patchFromDefinition, toDefinition } from './profile-form';
import { ProfileView } from './profile-view';
import { FieldErrors } from './profiles.store';

const SUMMARY_STEP = 5;

/**
 * Wizard de perfiles (JF-004): seis pasos y un resumen que valida antes de guardar. Acepta una
 * definición inicial (editar, duplicar, o el JSON pre-llenado de JF-014) y puede abrirse directo
 * en el resumen. No llama a la API: emite `save` y muestra los errores que le pasen.
 */
@Component({
  selector: 'app-profile-wizard',
  imports: [
    ReactiveFormsModule,
    MatStepperModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatCheckboxModule,
    MatButtonModule,
    ProfileView,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './profile-wizard.html',
})
export class ProfileWizard {
  /** Países y regiones que acepta la API (`GET /api/profiles/catalog`). */
  readonly catalog = input<ProfileCatalog | null>(null);
  readonly initial = input<ProfileDefinition | null>(null);
  readonly startAtSummary = input(false);
  readonly sources = input<SourceInfo[]>([]);
  readonly fieldErrors = input<FieldErrors | null>(null);
  readonly saving = input(false);
  readonly submitLabel = input('Guardar perfil');
  readonly save = output<ProfileDefinition>();

  protected readonly form = buildProfileForm(inject(FormBuilder));
  protected readonly countries = computed(() => countryOptions(this.catalog()?.countries ?? []));
  protected readonly regions = computed(() => regionOptions(this.catalog()?.regions ?? []));
  protected readonly languages = LANGUAGES;
  protected readonly workModes = WORK_MODES;
  protected readonly seniorities = SENIORITIES;
  protected readonly periods = SALARY_PERIODS;

  protected readonly stepIndex = signal(0);
  /** Se muestran los problemas del formulario después del primer intento de guardar. */
  protected readonly attempted = signal(false);

  /**
   * Sube con cada cambio del formulario. Un contador y no el último valor emitido: el estado
   * ("INVALID") se repite tecla a tecla y toSignal lo vería igual, congelando el resumen.
   */
  private readonly revision = toSignal(
    merge(this.form.valueChanges, this.form.statusChanges).pipe(scan((n) => n + 1, 0)),
    { initialValue: 0 },
  );
  protected readonly preview = computed(() => (this.revision(), toDefinition(this.form)));
  protected readonly problems = computed(() => (this.revision(), formProblems(this.form)));
  protected readonly apiErrors = computed(() =>
    Object.entries(this.fieldErrors() ?? {}).map(
      ([field, messages]) => `${fieldLabel(field)}: ${messages.join(' ')}`,
    ),
  );

  constructor() {
    effect(() => {
      const initial = this.initial();
      if (initial) {
        patchFromDefinition(this.form, initial);
      }
      this.stepIndex.set(this.startAtSummary() ? SUMMARY_STEP : 0);
    });
  }

  protected onStep(event: StepperSelectionEvent): void {
    this.stepIndex.set(event.selectedIndex);
  }

  /** Valida (PRF-001, PRF-002) y emite la definición; si falta algo, lo lista en el resumen. */
  submit(): void {
    this.attempted.set(true);
    this.form.markAllAsTouched();
    if (formProblems(this.form).length > 0) {
      return;
    }
    this.save.emit(toDefinition(this.form));
  }
}

/** "minSalary.currency" → "Salario mínimo (currency)"; "sources[0]" → "Fuentes". */
function fieldLabel(field: string): string {
  const [head, ...rest] = field.split('.');
  const key = head.replace(/\[\d+\]$/, '');
  const base = FIELD_LABELS[key] ?? field;
  return rest.length > 0 ? `${base} (${rest.join('.')})` : base;
}
