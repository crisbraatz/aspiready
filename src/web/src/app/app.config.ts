import { provideHttpClient, withInterceptors, withXsrfConfiguration } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';

import { routes } from './app.routes';
import { authenticationRedirectInterceptor } from './core/auth/authentication-redirect-interceptor';
import { generalRateLimitInterceptor } from './core/http/general-rate-limit-interceptor';
import { problemDetailsInterceptor } from './core/http/problem-details-interceptor';
import { xsrfConfiguration } from './core/http/xsrf-configuration';
import { provideNavigation } from './core/navigation/provide-navigation';
import { notesNavigation } from './features/notes/notes.navigation';
import { organizationNavigation } from './features/organizations/organizations.navigation';
import { platformNavigation } from './features/platform/platform.navigation';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideNavigation(...organizationNavigation, ...notesNavigation, ...platformNavigation),
    provideHttpClient(
      withXsrfConfiguration(xsrfConfiguration),
      withInterceptors([
        problemDetailsInterceptor,
        authenticationRedirectInterceptor,
        generalRateLimitInterceptor,
      ]),
    ),
  ],
};
