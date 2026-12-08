import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () => import('./home/home.page').then((m) => m.HomePage),
    title: 'Selrole',
  },
  {
    path: 'profiles',
    loadComponent: () => import('./profiles/profile-list.page').then((m) => m.ProfileListPage),
    title: 'Perfiles · Selrole',
  },
  {
    path: 'profiles/new',
    loadComponent: () => import('./profiles/profile-editor.page').then((m) => m.ProfileEditorPage),
    title: 'Nuevo perfil · Selrole',
  },
  {
    path: 'profiles/:id',
    loadComponent: () => import('./profiles/profile-detail.page').then((m) => m.ProfileDetailPage),
    title: 'Perfil · Selrole',
  },
  {
    path: 'profiles/:id/edit',
    loadComponent: () => import('./profiles/profile-editor.page').then((m) => m.ProfileEditorPage),
    title: 'Editar perfil · Selrole',
  },
  {
    path: 'profiles/:id/runs/:runId',
    loadComponent: () => import('./searches/run-results.page').then((m) => m.RunResultsPage),
    title: 'Resultados · Selrole',
  },
  {
    path: 'hidden',
    loadComponent: () => import('./searches/exclusions.page').then((m) => m.ExclusionsPage),
    title: 'Ocultas y bloqueadas · Selrole',
  },
  {
    path: 'applications',
    loadComponent: () =>
      import('./applications/application-list.page').then((m) => m.ApplicationListPage),
    title: 'Postulaciones · Selrole',
  },
  {
    path: 'applications/new',
    loadComponent: () =>
      import('./applications/application-form.page').then((m) => m.ApplicationFormPage),
    title: 'Nueva postulación · Selrole',
  },
  {
    path: 'applications/:id',
    loadComponent: () =>
      import('./applications/application-detail.page').then((m) => m.ApplicationDetailPage),
    title: 'Postulación · Selrole',
  },
  { path: '**', redirectTo: '' },
];
