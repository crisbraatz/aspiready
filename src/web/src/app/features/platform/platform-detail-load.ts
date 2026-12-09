import { problemOf } from '../../core/http/problem-code-of';
import { ProblemCode } from '../../core/http/problem-messages';

export interface PlatformDetailFailure {
  readonly kind: 'forbidden' | 'notFound' | 'failed';
}

export type PlatformDetailLoad<T> =
  { readonly kind: 'loaded'; readonly value: T } | PlatformDetailFailure;

export type PlatformDetailFailureState = 'forbidden' | 'notFound' | 'error';

export function detailLoadFailureOf(
  error: unknown,
  notFoundCode: ProblemCode,
): PlatformDetailFailure {
  const problem = problemOf(error);

  if (problem?.status === 403) {
    return { kind: 'forbidden' };
  }

  return { kind: problem?.code === notFoundCode ? 'notFound' : 'failed' };
}

export function failedStateOf(failure: PlatformDetailFailure): PlatformDetailFailureState {
  return failure.kind === 'failed' ? 'error' : failure.kind;
}
