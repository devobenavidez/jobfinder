import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { HealthResponse } from './api/generated/models/health-response';
import { HealthService } from './api/generated/services/health.service';
import { App } from './app';

function render(getHealth: () => ReturnType<HealthService['getHealth']>) {
  TestBed.configureTestingModule({
    imports: [App],
    providers: [{ provide: HealthService, useValue: { getHealth } }],
  });
  return TestBed.createComponent(App);
}

describe('App', () => {
  it('shows the Selrole brand and a theme toggle', async () => {
    const fixture = render(() => of<HealthResponse>({ status: 'Healthy', database: 'Healthy' }));

    await fixture.whenStable();

    const brand = fixture.nativeElement.querySelector('[data-testid="brand"]');
    const toggle = fixture.nativeElement.querySelector('[data-testid="theme-toggle"]');
    expect(brand?.textContent).toContain('Selrole');
    expect(toggle).not.toBeNull();
  });

  it('shows the API and database state returned by the generated client', async () => {
    const fixture = render(() => of<HealthResponse>({ status: 'Healthy', database: 'Healthy' }));

    await fixture.whenStable();

    const status = fixture.nativeElement.querySelector('[data-testid="health-status"]');
    const database = fixture.nativeElement.querySelector('[data-testid="health-database"]');
    expect(status?.textContent).toContain('Healthy');
    expect(database?.textContent).toContain('Healthy');
  });

  it('shows the database as unhealthy when the API answers 503', async () => {
    const body: HealthResponse = { status: 'Unhealthy', database: 'Unhealthy' };
    const fixture = render(() =>
      throwError(() => new HttpErrorResponse({ status: 503, error: body })),
    );

    await fixture.whenStable();

    const database = fixture.nativeElement.querySelector('[data-testid="health-database"]');
    expect(database?.textContent).toContain('Unhealthy');
  });

  it('shows an error when the API cannot be reached', async () => {
    const fixture = render(() => throwError(() => new HttpErrorResponse({ status: 0 })));

    await fixture.whenStable();

    const error = fixture.nativeElement.querySelector('[data-testid="health-error"]');
    expect(error?.textContent).toContain('No se pudo contactar la API');
  });
});
