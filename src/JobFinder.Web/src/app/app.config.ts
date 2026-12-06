import { provideHttpClient, withFetch } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    // Mismo origen: en desarrollo el proxy (proxy.conf.json) reenvía a la API; sin CORS abierto.
    provideHttpClient(withFetch()),
  ],
};
