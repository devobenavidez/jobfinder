import { ApplicationEventItem } from '@api/models/application-event-item';
import { ApplicationStatus } from '@api/models/application-status';
import { ClosedNotice } from '@api/models/closed-notice';

/** Estados en español (APP-004). */
export const STATUS_LABELS: Record<ApplicationStatus, string> = {
  Applied: 'Postulada',
  InProcess: 'En proceso',
  Offer: 'Oferta',
  Accepted: 'Aceptada',
  Rejected: 'Rechazada',
  Withdrawn: 'Retirada',
};

export const ALL_STATUSES = Object.keys(STATUS_LABELS) as ApplicationStatus[];

export function statusLabel(status: ApplicationStatus): string {
  return STATUS_LABELS[status];
}

/** Insignia de una oferta ya postulada (APP-008); en el estado inicial no repite "Postulada". */
export function appliedBadge(status: ApplicationStatus): string {
  return status === 'Applied' ? 'Postulada' : `Postulada (${statusLabel(status)})`;
}

/** Antigüedad del último cambio en palabras: "hoy", "hace 1 día", "hace N días". */
export function daysAgo(days: number): string {
  if (days <= 0) {
    return 'hoy';
  }
  return days === 1 ? 'hace 1 día' : `hace ${days} días`;
}

/** Aviso informativo de oferta cerrada (APP-009): no cambia estado, archivo ni reloj. */
export function closedNotice(closed: ClosedNotice, format: (date: string) => string): string {
  return `La oferta cerró en ${closed.sourceName} el ${format(closed.closedAt)}.`;
}

/** Una línea del historial. */
export function eventLabel(event: ApplicationEventItem): string {
  switch (event.kind) {
    case 'Created':
      return 'Postulación registrada';
    case 'Note':
      return 'Nota';
    case 'Reopen':
      return `Reabierta: ${statusLabel(event.fromStatus!)} → ${statusLabel(event.toStatus!)}`;
    default:
      return `${statusLabel(event.fromStatus!)} → ${statusLabel(event.toStatus!)}`;
  }
}
