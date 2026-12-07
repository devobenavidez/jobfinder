/**
 * Etiquetas en español de los vocabularios del perfil. Los valores válidos los da la API
 * (`GET /api/profiles/catalog`, de `CountryCodes` y `Regions`): aquí solo se traducen.
 */
const regionNames = new Intl.DisplayNames(['es'], { type: 'region' });
const languageNames = new Intl.DisplayNames(['es'], { type: 'language' });

/** Nombre del país en español; el código si el navegador no lo conoce. */
export function countryName(code: string): string {
  try {
    return regionNames.of(code) ?? code;
  } catch {
    return code;
  }
}

/** Nombre del idioma en español; el código si el navegador no lo conoce. */
export function languageName(code: string): string {
  try {
    return languageNames.of(code) ?? code;
  } catch {
    return code;
  }
}

export const REGIONS: readonly { value: string; label: string }[] = [
  { value: 'WORLDWIDE', label: 'Todo el mundo' },
  { value: 'AMERICAS', label: 'Américas' },
  { value: 'LATAM', label: 'Latinoamérica' },
  { value: 'NORTH_AMERICA', label: 'Norteamérica' },
  { value: 'EUROPE', label: 'Europa' },
  { value: 'EMEA', label: 'Europa, Medio Oriente y África' },
  { value: 'APAC', label: 'Asia-Pacífico' },
];

/** Opciones de país en español y ordenadas por nombre, a partir de los códigos de la API. */
export function countryOptions(codes: readonly string[]): { code: string; name: string }[] {
  return codes
    .map((code) => ({ code, name: countryName(code) }))
    .sort((a, b) => a.name.localeCompare(b.name, 'es'));
}

/**
 * Opciones de región: las conocidas en el orden de `REGIONS` y, al final, las que la API agregue
 * sin etiqueta todavía (se muestra el código).
 */
export function regionOptions(values: readonly string[]): { value: string; label: string }[] {
  const known = REGIONS.filter((r) => values.includes(r.value));
  const unknown = values
    .filter((v) => !REGIONS.some((r) => r.value === v))
    .map((value) => ({ value, label: value }));
  return [...known, ...unknown];
}

export const LANGUAGES: readonly { value: string; label: string }[] = [
  'es',
  'en',
  'pt',
  'fr',
  'de',
  'it',
].map((value) => ({ value, label: languageName(value) }));

export const WORK_MODES = [
  { value: 'Remote', label: 'Remoto' },
  { value: 'Hybrid', label: 'Híbrido' },
  { value: 'Onsite', label: 'Presencial' },
] as const;

export const SENIORITIES = [
  { value: 'Intern', label: 'Práctica' },
  { value: 'Junior', label: 'Junior' },
  { value: 'Mid', label: 'Semi senior' },
  { value: 'Senior', label: 'Senior' },
  { value: 'Lead', label: 'Lead / Staff' },
] as const;

export const SALARY_PERIODS = [
  { value: 'Year', label: 'por año' },
  { value: 'Month', label: 'por mes' },
  { value: 'Hour', label: 'por hora' },
] as const;

/** Etiqueta en español de un campo de la definición (para "qué cambió" y errores). */
export const FIELD_LABELS: Readonly<Record<string, string>> = {
  schemaVersion: 'Versión de esquema',
  name: 'Nombre',
  cvLabel: 'CV asociado',
  keywords: 'Palabras clave',
  titleTerms: 'Términos de título',
  excludedTerms: 'Palabras a excluir',
  languages: 'Idiomas',
  publishedWithinDays: 'Ventana de publicación',
  residenceCountry: 'País de residencia',
  acceptedRegions: 'Regiones aceptadas',
  workModes: 'Modalidad',
  seniorities: 'Seniority',
  minSalary: 'Salario mínimo',
  sources: 'Fuentes',
  staleAfterDays: 'Días para "sin respuesta"',
};
