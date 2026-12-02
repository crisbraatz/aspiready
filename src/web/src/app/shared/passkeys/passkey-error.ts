export type PasskeyFailure = 'cancelled' | 'failed' | 'unsupported';

export class PasskeyError extends Error {
  readonly failure: PasskeyFailure;

  constructor(failure: PasskeyFailure) {
    super(failure);
    this.name = 'PasskeyError';
    this.failure = failure;
  }
}
