import { TestBed } from '@angular/core/testing';
import { BlockedCompanyItem } from '@api/models/blocked-company-item';
import { HiddenGroupItem } from '@api/models/hidden-group-item';
import { SearchesService } from '@api/services/searches.service';
import { of } from 'rxjs';
import { ExclusionsPage } from './exclusions.page';

const blocked: BlockedCompanyItem[] = [
  { id: 'b1', companyName: 'Initech', createdAt: '2026-12-01T10:00:00Z', applications: 1 },
];
const hidden: HiddenGroupItem[] = [
  {
    groupId: 'g1',
    reason: 'Pide presencial',
    createdAt: '2026-12-02T10:00:00Z',
    title: 'Senior .NET Developer',
    company: 'Acme',
    sources: ['Himalayas', 'Jobicy'],
  },
  {
    groupId: 'g2',
    reason: null,
    createdAt: '2026-12-03T10:00:00Z',
    title: null,
    company: null,
    sources: [],
  },
];

async function render() {
  const unblockCompany = vi.fn(() => of(undefined));
  const unhideGroup = vi.fn(() => of(undefined));
  TestBed.configureTestingModule({
    imports: [ExclusionsPage],
    providers: [
      {
        provide: SearchesService,
        useValue: {
          listBlockedCompanies: () => of(blocked),
          listHiddenGroups: () => of(hidden),
          unblockCompany,
          unhideGroup,
        },
      },
    ],
  });
  const fixture = TestBed.createComponent(ExclusionsPage);
  await fixture.whenStable();
  fixture.detectChanges();
  return { fixture, element: fixture.nativeElement as HTMLElement, unblockCompany, unhideGroup };
}

describe('ExclusionsPage', () => {
  it('JOB_014_list_page_undoes', async () => {
    const { fixture, element, unblockCompany, unhideGroup } = await render();

    const blockedRows = element.querySelectorAll('[data-testid="blocked-row"]');
    expect(blockedRows).toHaveLength(1);
    expect(blockedRows[0].textContent).toContain('Initech');
    expect(blockedRows[0].textContent).toContain('1 postulación');
    const hiddenRows = element.querySelectorAll('[data-testid="hidden-row"]');
    expect(hiddenRows[0].textContent).toContain('Pide presencial');
    expect(hiddenRows[0].textContent).toContain('Himalayas, Jobicy');
    expect(hiddenRows[1].textContent).toContain('su contenido se retiró');

    element.querySelector<HTMLButtonElement>('[data-testid="unblock"]')!.click();
    element.querySelector<HTMLButtonElement>('[data-testid="unhide"]')!.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(unblockCompany).toHaveBeenCalledWith({ id: 'b1' });
    expect(unhideGroup).toHaveBeenCalledWith({ groupId: 'g1' });
    expect(element.querySelectorAll('[data-testid="blocked-row"]')).toHaveLength(0);
    expect(element.querySelectorAll('[data-testid="hidden-row"]')).toHaveLength(1);
  });
});
