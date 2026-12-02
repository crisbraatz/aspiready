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
  'signIn.failed': $localize`:@@problem.signIn.failed:We couldn't sign you in with that passkey. Try again.`,
  'signIn.challengeInvalid': $localize`:@@problem.signIn.challengeInvalid:This sign-in step has expired. Sign in with your passkey again.`,
  'totp.codeInvalid': $localize`:@@problem.totp.codeInvalid:That code isn't valid. Check your authenticator app and try again.`,
  'totp.code.format': $localize`:@@problem.totp.code.format:Enter the 6-digit code from your authenticator app.`,
  'totp.alreadyEnabled': $localize`:@@problem.totp.alreadyEnabled:Two-step verification is already on.`,
  'totp.notEnabled': $localize`:@@problem.totp.notEnabled:Two-step verification is already off.`,
  'grant.required': $localize`:@@problem.grant.required:Confirm it's you first.`,
  'grant.invalid': $localize`:@@problem.grant.invalid:Your confirmation has expired. Start again.`,
  'grant.ceremonyFailed': $localize`:@@problem.grant.ceremonyFailed:We couldn't confirm it's you. Start again.`,
  'authorization.forbidden': $localize`:@@problem.authorization.forbidden:You don't have permission to do this.`,
  'session.notFound': $localize`:@@problem.session.notFound:This session no longer exists.`,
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
