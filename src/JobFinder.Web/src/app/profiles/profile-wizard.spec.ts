import { TestBed } from '@angular/core/testing';
import { ProfileDefinition } from '@api/models/profile-definition';
import { ProfileWizard } from './profile-wizard';

const definition: ProfileDefinition = {
  schemaVersion: 1,
  name: '.NET backend remoto',
  keywords: ['.net', 'c#'],
  titleTerms: ['Senior'],
  residenceCountry: 'CO',
  acceptedRegions: ['LATAM'],
  workModes: ['Remote'],
  seniorities: ['Senior'],
  minSalary: { amount: 4000, currency: 'USD', period: 'Month' },
  sources: [],
  staleAfterDays: 21,
};

async function render(inputs: { initial?: ProfileDefinition | null; startAtSummary?: boolean }) {
  TestBed.configureTestingModule({ imports: [ProfileWizard] });
  const fixture = TestBed.createComponent(ProfileWizard);
  fixture.componentRef.setInput('initial', inputs.initial ?? null);
  fixture.componentRef.setInput('startAtSummary', inputs.startAtSummary ?? false);
  const saved: ProfileDefinition[] = [];
  fixture.componentInstance.save.subscribe((d) => saved.push(d));
  await fixture.whenStable();
  return { fixture, saved, element: fixture.nativeElement as HTMLElement };
}

function selectedStep(element: HTMLElement): string {
  return element.querySelector('[role="tab"][aria-selected="true"]')?.textContent?.trim() ?? '';
}

describe('ProfileWizard', () => {
  it('PRF_008_wizard_opens_prefilled_on_summary', async () => {
    const { element } = await render({ initial: definition, startAtSummary: true });

    expect(selectedStep(element)).toContain('Resumen');
    const summary = element.querySelector('[data-testid="wizard-summary"]')?.textContent ?? '';
    expect(summary).toContain('.NET backend remoto');
    expect(summary).toContain('.net, c#');
    expect(summary).toContain('4000 USD por mes');
    expect(element.querySelector('[data-testid="wizard-problems"]')).toBeNull();
  });

  it('opens on the first step by default', async () => {
    const { element } = await render({ initial: definition });

    expect(selectedStep(element)).toContain('Básico');
  });

  it('PRF_001_wizard_shows_missing_required_fields', async () => {
    const { fixture, saved, element } = await render({ initial: null, startAtSummary: true });

    (element.querySelector('[data-testid="wizard-save"]') as HTMLButtonElement).click();
    await fixture.whenStable();

    const problems = element.querySelector('[data-testid="wizard-problems"]')?.textContent ?? '';
    expect(problems).toContain('indica un nombre');
    expect(problems).toContain('al menos una palabra clave o un término de título');
    expect(problems).toContain('país de residencia');
    expect(saved).toEqual([]);
  });

  it('saves the prefilled definition from the summary', async () => {
    const { fixture, saved, element } = await render({ initial: definition, startAtSummary: true });

    (element.querySelector('[data-testid="wizard-save"]') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(saved).toHaveLength(1);
    expect(saved[0]).toMatchObject({
      name: '.NET backend remoto',
      keywords: ['.net', 'c#'],
      residenceCountry: 'CO',
      minSalary: { amount: 4000, currency: 'USD', period: 'Month' },
      staleAfterDays: 21,
    });
  });

  it('shows the API field errors in the summary', async () => {
    const { fixture, element } = await render({ initial: definition, startAtSummary: true });

    fixture.componentRef.setInput('fieldErrors', {
      residenceCountry: ['"XX" no es un código de país'],
    });
    await fixture.whenStable();

    expect(element.querySelector('[data-testid="wizard-api-errors"]')?.textContent).toContain(
      'País de residencia: "XX" no es un código de país',
    );
  });

  it('updates the summary while the user types', async () => {
    const { fixture, element } = await render({ initial: null, startAtSummary: true });
    const input = element.querySelector('input[formcontrolname="name"]') as HTMLInputElement;
    const keywords = element.querySelector('input[formcontrolname="keywords"]') as HTMLInputElement;

    // Se renderiza entre tecla y tecla, como en el navegador: el estado del formulario ya es
    // "INVALID" antes y después de cada cambio, y eso no debe congelar el resumen.
    for (const value of ['A', 'Ar', 'Arq', 'Arquitecto de software']) {
      input.value = value;
      input.dispatchEvent(new Event('input'));
      await fixture.whenStable();
    }
    keywords.value = '.net, azure';
    keywords.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    const summary = element.querySelector('[data-testid="wizard-summary"]')?.textContent ?? '';
    expect(summary).toContain('Arquitecto de software');
    expect(summary).toContain('.net, azure');
  });
});
