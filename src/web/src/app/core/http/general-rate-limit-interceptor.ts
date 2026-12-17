import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { tap } from 'rxjs';

import { GeneralRateLimit } from './general-rate-limit';
import { ProblemDetailsError } from './problem-details-error';

const tooManyRequests = 429;

export const generalRateLimitInterceptor: HttpInterceptorFn = (request, next) => {
  const generalRateLimit = inject(GeneralRateLimit);

  return next(request).pipe(
    tap({
      error: (error: unknown) => {
        if (!(error instanceof HttpErrorResponse) || error.status !== tooManyRequests) {
          return;
        }

        const problem = ProblemDetailsError.fromResponse(error);

        if (problem.code === 'rateLimit.general') {
          generalRateLimit.report(problem.retryAfterSeconds);
        }
      },
    }),
  );
};
