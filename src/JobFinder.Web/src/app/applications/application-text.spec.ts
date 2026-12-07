import { appliedBadge, daysAgo } from './application-text';

describe('application-text', () => {
  it('APP_008_badge_does_not_repeat_the_initial_state', () => {
    expect(appliedBadge('Applied')).toBe('Postulada');
    expect(appliedBadge('InProcess')).toBe('Postulada (En proceso)');
    expect(appliedBadge('Rejected')).toBe('Postulada (Rechazada)');
  });

  it('days_since_activity_reads_as_words', () => {
    expect(daysAgo(0)).toBe('hoy');
    expect(daysAgo(1)).toBe('hace 1 día');
    expect(daysAgo(36)).toBe('hace 36 días');
  });
});
