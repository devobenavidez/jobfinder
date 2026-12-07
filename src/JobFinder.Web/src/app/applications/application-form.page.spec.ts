import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { ApplicationDetail } from '@api/models/application-detail';
import { ManualApplicationRequest } from '@api/models/manual-application-request';
import { ApplicationsService } from '@api/services/applications.service';
import { ProfilesService } from '@api/services/profiles.service';
import { SourcesService } from '@api/services/sources.service';
import { Observable, of } from 'rxjs';
import { ApplicationFormPage } from './application-form.page';
import { application } from './application-test-data';

describe('ApplicationFormPage', () => {
  it('APP_002_manual_form_creates_application', async () => {
    const createManualApplication = vi.fn<
      (params: { body: ManualApplicationRequest }) => Observable<ApplicationDetail>
    >(() => of(application({ id: 'm1', origin: 'Manual' })));
    TestBed.configureTestingModule({
      imports: [ApplicationFormPage],
      providers: [
        provideRouter([]),
        { provide: ApplicationsService, useValue: { createManualApplication } },
        { provide: ProfilesService, useValue: { listProfiles: () => of([]) } },
        { provide: SourcesService, useValue: { listSources: () => of([]) } },
      ],
    });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(ApplicationFormPage);
    await fixture.whenStable();
    const element: HTMLElement = fixture.nativeElement;
    const input = (id: string) => element.querySelector<HTMLInputElement>(`[data-testid="${id}"]`)!;
    const save = input('save') as unknown as HTMLButtonElement;

    const today = input('applied-on').value;
    expect(today).toMatch(/^\d{4}-\d{2}-\d{2}$/);
    expect(input('applied-on').max).toBe(today);
    expect(save.disabled).toBe(true);

    for (const [id, value] of [
      ['title', ' Backend Dev '],
      ['company', 'Initech'],
      ['applied-on', '2026-11-30'],
      ['source-name', 'LinkedIn'],
    ]) {
      input(id).value = value;
      input(id).dispatchEvent(new Event('input'));
    }
    fixture.detectChanges();
    expect(save.disabled).toBe(false);
    save.click();
    await fixture.whenStable();

    expect(createManualApplication).toHaveBeenCalledWith({
      body: {
        title: 'Backend Dev',
        company: 'Initech',
        appliedOn: '2026-11-30',
        applyUrl: null,
        sourceName: 'LinkedIn',
        cvLabel: null,
        profileId: null,
        description: null,
      },
    });
    expect(navigate).toHaveBeenCalledWith(['/applications', 'm1']);
  });

  it('APP_002_manual_form_rejects_a_future_date', async () => {
    const createManualApplication = vi.fn();
    TestBed.configureTestingModule({
      imports: [ApplicationFormPage],
      providers: [
        provideRouter([]),
        { provide: ApplicationsService, useValue: { createManualApplication } },
        { provide: ProfilesService, useValue: { listProfiles: () => of([]) } },
        { provide: SourcesService, useValue: { listSources: () => of([]) } },
      ],
    });
    const fixture = TestBed.createComponent(ApplicationFormPage);
    await fixture.whenStable();
    const element: HTMLElement = fixture.nativeElement;
    const input = (id: string) => element.querySelector<HTMLInputElement>(`[data-testid="${id}"]`)!;

    for (const [id, value] of [
      ['title', 'Dev'],
      ['company', 'Initech'],
      ['applied-on', '2999-01-01'],
    ]) {
      input(id).value = value;
      input(id).dispatchEvent(new Event('input'));
    }
    input('applied-on').dispatchEvent(new Event('blur'));
    fixture.detectChanges();

    expect((input('save') as unknown as HTMLButtonElement).disabled).toBe(true);
    expect(element.textContent).toContain('La fecha no puede ser posterior a hoy.');
  });
});
