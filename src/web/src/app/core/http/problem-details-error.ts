import { HttpErrorResponse } from '@angular/common/http';

import { problemMessage, ProblemCode, toProblemCode } from './problem-messages';

export type FieldErrors = Readonly<Record<string, readonly ProblemCode[]>>;

export class ProblemDetailsError extends Error {
  readonly status: number;
  readonly code: ProblemCode;
  readonly fieldErrors: FieldErrors;
  readonly retryAfterSeconds: number | null;

  constructor(init: {
    status: number;
    code: ProblemCode;
    fieldErrors: FieldErrors;
    retryAfterSeconds: number | null;
  }) {
    super(problemMessage(init.code));
    this.name = 'ProblemDetailsError';
    this.status = init.status;
    this.code = init.code;
    this.fieldErrors = init.fieldErrors;
    this.retryAfterSeconds = init.retryAfterSeconds;
  }

  static fromResponse(response: HttpErrorResponse): ProblemDetailsError {
    const body: unknown = response.error;
    const record = isRecord(body) ? body : {};

    return new ProblemDetailsError({
      status: response.status,
      code: toProblemCode(record['code']),
      fieldErrors: toFieldErrors(record['errors']),
      retryAfterSeconds: toRetryAfterSeconds(response.headers.get('Retry-After')),
    });
  }
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function toFieldErrors(errors: unknown): FieldErrors {
  if (!isRecord(errors)) {
    return {};
  }

  return Object.fromEntries(
    Object.entries(errors).map(([field, codes]) => [
      field,
      Array.isArray(codes) ? codes.map((code) => toProblemCode(code)) : [],
    ]),
  );
}

function toRetryAfterSeconds(header: string | null): number | null {
  if (header === null || header.trim() === '') {
    return null;
  }

  const seconds = Number(header);

  return Number.isFinite(seconds) && seconds >= 0 ? seconds : null;
}
