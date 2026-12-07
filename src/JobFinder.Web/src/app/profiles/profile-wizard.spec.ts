import { TestBed } from '@angular/core/testing';
import { ProfileCatalog } from '@api/models/profile-catalog';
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

async function render(inputs: {
  initial?: ProfileDefinition | null;
  startAtSummary?: boolean;
  catalog?: ProfileCatalog | null;
}) {
  TestBed.configureTestingModule({ imports: [ProfileWizard] });
  const fixture = TestBed.createComponent(ProfileWizard);
  fixture.componentRef.setInput('catalog', inputs.catalog ?? null);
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

  it('PRF_002_wizard_offers_the_countries_and_regions_from_the_api', async () => {
    const { fixture, element } = await render({
      catalog: { countries: ['MX', 'CO'], regions: ['LATAM', 'EUROPE'] },
    });

    const optionsOf = async (name: string) => {
      const trigger = element.querySelector(`mat-select[formcontrolname="${name}"]`) as HTMLElement;
      trigger.click();
      await fixture.whenStable();
      // Solo el panel de este desplegable: el anterior puede seguir en el DOM mientras se cierra.
      const panel = document.getElementById(trigger.getAttribute('aria-controls') ?? '');
      const texts = [...(panel?.querySelectorAll('mat-option') ?? [])].map((o) =>
        o.textContent?.trim(),
      );
      document.querySelector<HTMLElement>('.cdk-overlay-backdrop')?.click();
      await fixture.whenStable();
      return texts;
    };

    expect(await optionsOf('residenceCountry')).toEqual(['Colombia (CO)', 'México (MX)']);
    expect(await optionsOf('acceptedRegions')).toEqual(['Latinoamérica', 'Europa']);
  });

  it('step headers show numbers, never icon-font ligature text', async () => {
    const { fixture, element } = await render({ initial: definition });

    // Pasar al paso 2 deja el 1 como "editado": Material pondría la ligadura "create" (o "done")
    // de la fuente Material Icons, que la app no carga.
    (element.querySelectorAll('[role="tab"]')[1] as HTMLElement).click();
    await fixture.whenStable();

    const headers = [...element.querySelectorAll('[role="tab"]')].map(
      (t) => t.textContent?.trim() ?? '',
    );
    expect(headers[0]).toMatch(/^1\s*Básico$/);
    expect(headers.join(' ')).not.toMatch(/create|done|edit/);
  });
});
