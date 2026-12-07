import {
  AbstractControl,
  FormBuilder,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { ProfileDefinition } from '@api/models/profile-definition';
import { SalaryPeriod } from '@api/models/salary-period';
import { Seniority } from '@api/models/seniority';
import { WorkMode } from '@api/models/work-mode';

/** Límite de texto que también exige la API (`ProfileLimits.TextLength`). */
export const TEXT_LENGTH = 100;

const notBlank: ValidatorFn = (control) =>
  typeof control.value === 'string' && control.value.trim().length === 0
    ? { required: true }
    : null;

/** PRF-001: al menos una palabra clave o un término de título. */
const keywordOrTitle: ValidatorFn = (group: AbstractControl): ValidationErrors | null => {
  const keywords = splitTerms(group.get('keywords')?.value ?? '');
  const titles = splitTerms(group.get('titleTerms')?.value ?? '');
  return keywords.length + titles.length === 0 ? { keywordOrTitle: true } : null;
};

/** Formulario tipado del wizard: un grupo por paso. */
export function buildProfileForm(fb: FormBuilder) {
  const nn = fb.nonNullable;
  return nn.group({
    basics: nn.group({
      name: nn.control('', [Validators.required, notBlank, Validators.maxLength(TEXT_LENGTH)]),
      cvLabel: nn.control('', [Validators.maxLength(TEXT_LENGTH)]),
    }),
    search: nn.group(
      {
        keywords: nn.control(''),
        titleTerms: nn.control(''),
        excludedTerms: nn.control(''),
        languages: nn.control<string[]>([]),
        publishedWithinDays: fb.control<number | null>(null, [Validators.min(1)]),
      },
      { validators: keywordOrTitle },
    ),
    location: nn.group({
      residenceCountry: nn.control('', [Validators.required, Validators.pattern(/^[A-Z]{2}$/)]),
      acceptedRegions: nn.control<string[]>([]),
      workModes: nn.control<WorkMode[]>([]),
    }),
    level: nn.group({
      seniorities: nn.control<Seniority[]>([]),
      hasMinSalary: nn.control(false),
      minAmount: fb.control<number | null>(null, [Validators.min(1)]),
      currency: nn.control('USD', [Validators.pattern(/^[A-Z]{3}$/)]),
      period: nn.control<SalaryPeriod>('Year'),
    }),
    tracking: nn.group({
      sources: nn.control<string[]>([]),
      staleAfterDays: nn.control(21, [Validators.required, Validators.min(1)]),
    }),
  });
}

export type ProfileForm = ReturnType<typeof buildProfileForm>;

/** "a, b ,, c" → ["a", "b", "c"], sin repetidos (sin distinguir mayúsculas). */
export function splitTerms(value: string): string[] {
  const seen = new Set<string>();
  const terms: string[] = [];
  for (const raw of value.split(',')) {
    const term = raw.trim();
    if (term.length > 0 && !seen.has(term.toLowerCase())) {
      seen.add(term.toLowerCase());
      terms.push(term);
    }
  }
  return terms;
}

/** Carga una definición en el formulario (editar, duplicar, o pre-llenado de JF-014). */
export function patchFromDefinition(form: ProfileForm, definition: ProfileDefinition): void {
  form.reset();
  form.patchValue({
    basics: { name: definition.name ?? '', cvLabel: definition.cvLabel ?? '' },
    search: {
      keywords: (definition.keywords ?? []).join(', '),
      titleTerms: (definition.titleTerms ?? []).join(', '),
      excludedTerms: (definition.excludedTerms ?? []).join(', '),
      languages: definition.languages ?? [],
      publishedWithinDays: definition.publishedWithinDays ?? null,
    },
    location: {
      residenceCountry: (definition.residenceCountry ?? '').toUpperCase(),
      acceptedRegions: definition.acceptedRegions ?? [],
      workModes: (definition.workModes ?? []).filter((m) => m !== 'Unknown'),
    },
    level: {
      seniorities: definition.seniorities ?? [],
      hasMinSalary: definition.minSalary != null,
      minAmount: definition.minSalary?.amount ?? null,
      currency: definition.minSalary?.currency ?? 'USD',
      period:
        definition.minSalary?.period && definition.minSalary.period !== 'Unknown'
          ? definition.minSalary.period
          : 'Year',
    },
    tracking: {
      sources: definition.sources ?? [],
      staleAfterDays: definition.staleAfterDays ?? 21,
    },
  });
}

/** Definición a enviar a la API (que normaliza y valida de nuevo). */
export function toDefinition(form: ProfileForm): ProfileDefinition {
  const v = form.getRawValue();
  return {
    schemaVersion: 1,
    name: v.basics.name.trim(),
    cvLabel: v.basics.cvLabel.trim() || null,
    keywords: splitTerms(v.search.keywords),
    titleTerms: splitTerms(v.search.titleTerms),
    excludedTerms: splitTerms(v.search.excludedTerms),
    languages: v.search.languages,
    publishedWithinDays: v.search.publishedWithinDays,
    residenceCountry: v.location.residenceCountry,
    acceptedRegions: v.location.acceptedRegions,
    workModes: v.location.workModes,
    seniorities: v.level.seniorities,
    minSalary:
      v.level.hasMinSalary && v.level.minAmount != null
        ? {
            amount: v.level.minAmount,
            currency: v.level.currency.trim().toUpperCase(),
            period: v.level.period,
          }
        : null,
    sources: v.tracking.sources,
    staleAfterDays: v.tracking.staleAfterDays,
  };
}

/** Lo que falta o está mal, en español y por paso, para el resumen del wizard (PRF-001, PRF-002). */
export function formProblems(form: ProfileForm): string[] {
  const problems: string[] = [];
  const c = form.controls;
  if (c.basics.controls.name.invalid)
    problems.push('Básico: indica un nombre (hasta 100 caracteres).');
  if (c.basics.controls.cvLabel.invalid)
    problems.push('Básico: la etiqueta del CV admite hasta 100 caracteres.');
  if (c.search.hasError('keywordOrTitle'))
    problems.push('Búsqueda: indica al menos una palabra clave o un término de título.');
  if (c.search.controls.publishedWithinDays.invalid)
    problems.push('Búsqueda: la ventana de publicación debe ser de al menos 1 día.');
  if (c.location.controls.residenceCountry.invalid)
    problems.push('Ubicación: indica tu país de residencia.');
  if (c.level.controls.hasMinSalary.value) {
    if (c.level.controls.minAmount.value == null || c.level.controls.minAmount.invalid)
      problems.push('Nivel y salario: el salario mínimo debe ser mayor que cero.');
    if (c.level.controls.currency.invalid)
      problems.push('Nivel y salario: la moneda es un código de 3 letras (USD, EUR, COP…).');
  }
  if (c.tracking.controls.staleAfterDays.invalid)
    problems.push('Seguimiento: los días para "sin respuesta" deben ser al menos 1.');
  return problems;
}
