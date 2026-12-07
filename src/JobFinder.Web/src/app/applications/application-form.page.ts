import { formatDate } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, LOCALE_ID } from '@angular/core';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { ProfilesStore } from '../profiles/profiles.store';
import { ApplicationsStore } from './applications.store';

/** Fecha ISO (yyyy-MM-dd) no posterior a `max`; las ISO se comparan como texto. */
function notAfter(max: string): ValidatorFn {
  return (control: AbstractControl<string>): ValidationErrors | null =>
    control.value && control.value > max ? { future: true } : null;
}

/** Registrar a mano una postulación hecha fuera de la app (APP-002). */
@Component({
  selector: 'app-application-form-page',
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatInputModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="flex flex-col gap-4">
      <a mat-button routerLink="/applications" class="self-start">← Postulaciones</a>
      <h2 class="text-2xl font-semibold text-fg">Nueva postulación</h2>
      <p class="text-fg-secondary">
        Para las que hiciste fuera de Selrole (por ejemplo, LinkedIn).
      </p>

      @if (store.error(); as error) {
        <p role="alert" class="rounded-md bg-error/10 p-3 text-error-ink">{{ error }}</p>
      }

      <form [formGroup]="form" (ngSubmit)="submit()" class="flex flex-col gap-1">
        <mat-form-field>
          <mat-label>Título del cargo</mat-label>
          <input matInput data-testid="title" formControlName="title" maxlength="300" required />
          @if (fieldError('title'); as e) {
            <mat-error>{{ e }}</mat-error>
          }
        </mat-form-field>
        <mat-form-field>
          <mat-label>Empresa</mat-label>
          <input
            matInput
            data-testid="company"
            formControlName="company"
            maxlength="300"
            required
          />
          @if (fieldError('company'); as e) {
            <mat-error>{{ e }}</mat-error>
          }
        </mat-form-field>
        <mat-form-field>
          <mat-label>Fecha</mat-label>
          <input
            matInput
            data-testid="applied-on"
            type="date"
            formControlName="appliedOn"
            [max]="today"
            required
          />
          @if (form.controls.appliedOn.hasError('future')) {
            <mat-error>La fecha no puede ser posterior a hoy.</mat-error>
          }
          @if (fieldError('appliedOn'); as e) {
            <mat-error>{{ e }}</mat-error>
          }
        </mat-form-field>
        <mat-form-field>
          <mat-label>URL (opcional)</mat-label>
          <input
            matInput
            data-testid="apply-url"
            type="url"
            formControlName="applyUrl"
            maxlength="2000"
          />
          @if (fieldError('applyUrl'); as e) {
            <mat-error>{{ e }}</mat-error>
          }
        </mat-form-field>
        <mat-form-field>
          <mat-label>Fuente (opcional)</mat-label>
          <input
            matInput
            data-testid="source-name"
            formControlName="sourceName"
            placeholder="LinkedIn"
            maxlength="200"
          />
        </mat-form-field>
        <mat-form-field>
          <mat-label>Etiqueta de CV (opcional)</mat-label>
          <input matInput data-testid="cv-label" formControlName="cvLabel" maxlength="200" />
        </mat-form-field>
        <label class="flex flex-col gap-1 pb-4 text-fg-secondary">
          Perfil (opcional; define los días para "Sin respuesta")
          <select
            data-testid="profile"
            formControlName="profileId"
            class="rounded-md border border-border bg-surface p-2 text-fg"
          >
            <option value="">Sin perfil (21 días)</option>
            @for (p of profiles.profiles(); track p.id) {
              <option [value]="p.id">{{ p.name }}</option>
            }
          </select>
        </label>
        <mat-form-field>
          <mat-label>Descripción de la oferta (opcional)</mat-label>
          <textarea
            matInput
            data-testid="description"
            formControlName="description"
            rows="5"
          ></textarea>
        </mat-form-field>
        <button
          mat-flat-button
          type="submit"
          data-testid="save"
          class="self-start"
          [disabled]="form.invalid || store.saving()"
        >
          Guardar postulación
        </button>
      </form>
    </section>
  `,
})
export class ApplicationFormPage {
  protected readonly store = inject(ApplicationsStore);
  protected readonly profiles = inject(ProfilesStore);
  private readonly router = inject(Router);
  private readonly locale = inject(LOCALE_ID);
  /** Hoy en la zona del usuario: la API no la conoce y tolera un día (APP-002). */
  protected readonly today = formatDate(new Date(), 'yyyy-MM-dd', this.locale);

  protected readonly form = inject(NonNullableFormBuilder).group({
    title: ['', Validators.required],
    company: ['', Validators.required],
    appliedOn: [this.today, [Validators.required, notAfter(this.today)]],
    applyUrl: [''],
    sourceName: [''],
    cvLabel: [''],
    profileId: [''],
    description: [''],
  });

  constructor() {
    this.store.clearErrors();
    void this.profiles.loadProfiles();
  }

  protected fieldError(field: string): string | null {
    return this.store.fieldErrors()?.[field]?.[0] ?? null;
  }

  protected async submit(): Promise<void> {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const created = await this.store.createManual({
      title: v.title.trim(),
      company: v.company.trim(),
      appliedOn: v.appliedOn,
      applyUrl: v.applyUrl.trim() || null,
      sourceName: v.sourceName.trim() || null,
      cvLabel: v.cvLabel.trim() || null,
      profileId: v.profileId || null,
      description: v.description.trim() || null,
    });
    if (created) await this.router.navigate(['/applications', created.summary.id]);
  }
}
