import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { Router, RouterLink } from '@angular/router';
import { ProfileDefinition } from '@api/models/profile-definition';
import { TEXT_LENGTH } from './profile-form';
import { ProfileWizard } from './profile-wizard';
import { ProfilesStore } from './profiles.store';

const COPY_SUFFIX = ' (copia)';

/**
 * Nuevo, editar (`/profiles/:id/edit`) y duplicar (`/profiles/new?from=<id>`). Duplicar parte de la
 * versión vigente del original y crea un perfil nuevo, que empieza en versión 1 (PRF-006).
 */
@Component({
  selector: 'app-profile-editor-page',
  imports: [ProfileWizard, RouterLink, MatButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="flex flex-col gap-4">
      <div class="flex items-center justify-between gap-4">
        <h2 class="text-2xl font-semibold text-fg">{{ title() }}</h2>
        <a mat-button [routerLink]="id() ? ['/profiles', id()] : ['/profiles']">Cancelar</a>
      </div>

      @if (store.error(); as error) {
        <p
          data-testid="editor-error"
          role="alert"
          class="rounded-md bg-error/10 p-3 text-error-ink"
        >
          {{ error }}
        </p>
      }

      @if (ready()) {
        <app-profile-wizard
          [catalog]="store.catalog()"
          [initial]="initial()"
          [sources]="store.sources()"
          [fieldErrors]="store.fieldErrors()"
          [saving]="store.saving()"
          [submitLabel]="id() ? 'Guardar cambios' : 'Crear perfil'"
          (save)="onSave($event)"
        />
      }
    </section>
  `,
})
export class ProfileEditorPage {
  /** Parámetro de ruta: perfil a editar. */
  readonly id = input<string>();
  /** Query param: perfil a duplicar. */
  readonly from = input<string>();

  protected readonly store = inject(ProfilesStore);
  private readonly router = inject(Router);

  protected readonly initial = signal<ProfileDefinition | null>(null);
  protected readonly ready = signal(false);
  protected readonly title = computed(() =>
    this.id() ? 'Editar perfil' : this.from() ? 'Duplicar perfil' : 'Nuevo perfil',
  );

  constructor() {
    effect(() => {
      const id = this.id();
      const from = this.from();
      untracked(() => void this.load(id, from));
    });
  }

  protected async onSave(definition: ProfileDefinition): Promise<void> {
    const id = this.id();
    if (id) {
      const updated = await this.store.update(id, definition);
      if (updated) await this.router.navigateByUrl(`/profiles/${id}`);
      return;
    }
    const created = await this.store.create(definition);
    if (created) await this.router.navigateByUrl(`/profiles/${created.id}`);
  }

  private async load(id: string | undefined, from: string | undefined): Promise<void> {
    this.ready.set(false);
    this.store.clearErrors();
    void this.store.loadSources();
    void this.store.loadCatalog();
    const source = id ?? from;
    if (!source) {
      this.initial.set(null);
      this.ready.set(true);
      return;
    }
    const detail = await this.store.getProfile(source);
    if (!detail) return; // el error queda en store.error()
    const definition = detail.definition;
    this.initial.set(
      id
        ? definition
        : {
            ...definition,
            name: definition.name?.slice(0, TEXT_LENGTH - COPY_SUFFIX.length) + COPY_SUFFIX,
          },
    );
    this.ready.set(true);
  }
}
