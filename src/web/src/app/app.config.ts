import { provideHttpClient, withInterceptors, withXsrfConfiguration } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter } from '@angular/router';

import { routes } from './app.routes';
import { authenticationRedirectInterceptor } from './core/auth/authentication-redirect-interceptor';
import { problemDetailsInterceptor } from './core/http/problem-details-interceptor';
import { xsrfConfiguration } from './core/http/xsrf-configuration';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(
      withXsrfConfiguration(xsrfConfiguration),
      withInterceptors([problemDetailsInterceptor, authenticationRedirectInterceptor]),
    ),
  ],
};
