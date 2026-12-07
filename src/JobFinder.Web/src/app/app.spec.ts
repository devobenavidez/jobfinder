import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';

describe('App', () => {
  it('shows the Selrole brand, the profiles link and a theme toggle', async () => {
    TestBed.configureTestingModule({ imports: [App], providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(App);

    await fixture.whenStable();

    const element: HTMLElement = fixture.nativeElement;
    expect(element.querySelector('[data-testid="brand"]')?.textContent).toContain('Selrole');
    expect(element.querySelector('[data-testid="nav-profiles"]')?.getAttribute('href')).toBe(
      '/profiles',
    );
    expect(element.querySelector('[data-testid="theme-toggle"]')).not.toBeNull();
  });
});
