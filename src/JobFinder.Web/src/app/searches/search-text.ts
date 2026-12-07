import { PostingLink } from '@api/models/posting-link';
import { SourceRunStatus } from '@api/models/source-run-status';
import { REGIONS } from '../profiles/profile-catalogs';

const MODES: Record<string, string> = {
  Remote: 'Remoto',
  Hybrid: 'Híbrido',
  Onsite: 'Presencial',
  Unknown: 'Modalidad no indicada',
};

export function modeLabel(mode: string): string {
  return MODES[mode] ?? mode;
}

const MAX_COUNTRIES = 6;

/**
 * Regiones con su nombre en español y luego países; una lista larga (Himalayas expande LATAM en
 * decenas de códigos) se corta en cinco y el conteo del resto.
 */
export function placeLabel(posting: PostingLink): string {
  const regions = posting.regions.map((r) => REGIONS.find((x) => x.value === r)?.label ?? r);
  const countries =
    posting.countries.length > MAX_COUNTRIES
      ? [
          `${posting.countries.slice(0, MAX_COUNTRIES - 1).join(', ')} y ${posting.countries.length - (MAX_COUNTRIES - 1)} países más`,
        ]
      : posting.countries;
  const places = [...regions, ...countries];
  return places.length > 0 ? places.join(', ') : 'Ubicación no indicada';
}

const normalized = (text: string) => text.trim().toLocaleLowerCase('es');

/** Misma oferta a la vista (título y empresa sin importar mayúsculas): el enlace no repite subtítulo. */
export function sameOffer(a: PostingLink, b: PostingLink): boolean {
  return (
    normalized(a.title) === normalized(b.title) && normalized(a.company) === normalized(b.company)
  );
}

/** "3 h", "25 min", "2 días": cuánto antes de `reference` se obtuvieron los datos. */
export function ageLabel(fetchedAt: string, reference: string): string {
  const minutes = Math.max(0, Math.round((Date.parse(reference) - Date.parse(fetchedAt)) / 60_000));
  if (minutes < 60) return `${minutes} min`;
  const hours = Math.round(minutes / 60);
  return hours < 48 ? `${hours} h` : `${Math.round(hours / 24)} días`;
}

/** Texto del estado de una fuente en una ejecución (JOB-010); `limitedUntil` llega ya formateado. */
export function sourceStatusLabel(
  status: SourceRunStatus,
  startedAt: string,
  limitedUntil: string | null,
): string {
  const data = status.dataFetchedAt
    ? `datos de hace ${ageLabel(status.dataFetchedAt, startedAt)}, ${status.postings} ofertas`
    : 'sin datos';
  switch (status.state) {
    case 'Queried':
      return `consultada, ${status.postings} ofertas`;
    case 'Cached':
      return `sin llamar: ${data}`;
    case 'Limited':
      return `limitada hasta ${limitedUntil ?? '—'}, ${data}`;
    case 'Failed':
      return `falló, ${data}`;
  }
}
