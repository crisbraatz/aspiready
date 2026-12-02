export const problemMessages = {
  'problem.generic': $localize`:@@problem.generic:Something went wrong. Try again.`,
  'invitation.invalid': $localize`:@@problem.invitation.invalid:This invitation link is not valid.`,
  'invitation.expired': $localize`:@@problem.invitation.expired:This invitation link has expired.`,
  'invitation.passkeyFailed': $localize`:@@problem.invitation.passkeyFailed:We couldn't create your passkey. Try again.`,
  'account.name.required': $localize`:@@problem.account.name.required:Enter your name.`,
  'account.name.tooLong': $localize`:@@problem.account.name.tooLong:Use 100 characters or fewer.`,
  'antiforgery.invalid': $localize`:@@problem.antiforgery.invalid:Your session check failed. Reload the page and try again.`,
  'rateLimit.exceeded': $localize`:@@problem.rateLimit.exceeded:Too many attempts. Try again later.`,
  'rateLimit.unavailable': $localize`:@@problem.rateLimit.unavailable:The service is unavailable right now. Try again soon.`,
  'authentication.required': $localize`:@@problem.authentication.required:Sign in to continue.`,
} as const;

export type ProblemCode = keyof typeof problemMessages;

export function toProblemCode(value: unknown): ProblemCode {
  if (typeof value === 'string' && Object.hasOwn(problemMessages, value)) {
    return value as ProblemCode;
  }

  return 'problem.generic';
}

export function problemMessage(code: ProblemCode): string {
  return problemMessages[code];
}
