import { ApplicationEventItem } from '@api/models/application-event-item';
import { ApplicationStatus } from '@api/models/application-status';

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
