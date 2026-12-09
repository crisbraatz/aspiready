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
  'totp.code.format': $localize`:@@problem.totp.code.format:Enter the 6‑digit code from your authenticator app.`,
  'totp.alreadyEnabled': $localize`:@@problem.totp.alreadyEnabled:Two-step verification is already on.`,
  'totp.notEnabled': $localize`:@@problem.totp.notEnabled:Two-step verification is already off.`,
  'grant.required': $localize`:@@problem.grant.required:Confirm it's you first.`,
  'grant.invalid': $localize`:@@problem.grant.invalid:Your confirmation has expired. Start again.`,
  'grant.ceremonyFailed': $localize`:@@problem.grant.ceremonyFailed:We couldn't confirm it's you. Start again.`,
  'authorization.forbidden': $localize`:@@problem.authorization.forbidden:You don't have permission to do this.`,
  'recovery.invalid': $localize`:@@problem.recovery.invalid:Your recovery expired. Start again.`,
  'recovery.email.format': $localize`:@@problem.recovery.email.format:Enter a valid e-mail address.`,
  'recovery.resendTooSoon': $localize`:@@problem.recovery.resendTooSoon:Wait a moment before asking for a new code.`,
  'recovery.proofInvalid': $localize`:@@problem.recovery.proofInvalid:The code or the recovery key is incorrect.`,
  'recovery.attemptsExhausted': $localize`:@@problem.recovery.attemptsExhausted:Too many wrong attempts. Contact support to get back into your account.`,
  'recovery.code.format': $localize`:@@problem.recovery.code.format:Enter the 6‑digit code from your e-mail.`,
  'recovery.key.format': $localize`:@@problem.recovery.key.format:Enter all 32 characters of your recovery key.`,
  'recovery.passkeyFailed': $localize`:@@problem.recovery.passkeyFailed:We couldn't create your new passkey. Try again.`,
  'recovery.totpNotRequired': $localize`:@@problem.recovery.totpNotRequired:This account doesn't use two-step verification, so this step isn't needed.`,
  'recovery.incomplete': $localize`:@@problem.recovery.incomplete:Finish the earlier steps before completing your recovery.`,
  'organization.name.required': $localize`:@@problem.organization.name.required:Enter the organization's name.`,
  'organization.name.tooLong': $localize`:@@problem.organization.name.tooLong:Use 100 characters or fewer.`,
  'organization.name.taken': $localize`:@@problem.organization.name.taken:That name is already in use. Choose another one.`,
  'organization.notFound': $localize`:@@problem.organization.notFound:We couldn't find that organization.`,
  'organization.preparing': $localize`:@@problem.organization.preparing:This organization is still being prepared. Try again in a moment.`,
  'organization.alreadyConfigured': $localize`:@@problem.organization.alreadyConfigured:This organization is already set up.`,
  'organization.multipleNotAllowed': $localize`:@@problem.organization.multipleNotAllowed:This installation runs a single organization.`,
  'organization.versionMismatch': $localize`:@@problem.organization.versionMismatch:Someone else changed this organization. We loaded the latest version. Review it and try again.`,
  'organization.logo.tooLarge': $localize`:@@problem.organization.logo.tooLarge:That image is too large. Choose a smaller one.`,
  'organization.logo.unsupported': $localize`:@@problem.organization.logo.unsupported:That image format isn't supported. Use JPEG or PNG.`,
  'storage.unavailable': $localize`:@@problem.storage.unavailable:Image storage is unavailable right now. Try again soon.`,
  'invitation.email.format': $localize`:@@problem.invitation.email.format:Enter a valid e-mail address.`,
  'invitation.notPending': $localize`:@@problem.invitation.notPending:This invitation can no longer be changed.`,
  'invitation.changed': $localize`:@@problem.invitation.changed:The invitation changed while we worked. Try again.`,
  'invitation.wrongAccount': $localize`:@@problem.invitation.wrongAccount:This invitation is for a different account.`,
  'membership.notFound': $localize`:@@problem.membership.notFound:We couldn't find that member.`,
  'membership.alreadyMember': $localize`:@@problem.membership.alreadyMember:This person is already a member of the organization.`,
  'membership.self': $localize`:@@problem.membership.self:You can't change your own membership. Ask another administrator.`,
  'membership.lastAdministrator': $localize`:@@problem.membership.lastAdministrator:The organization needs at least one active administrator. Make someone else an administrator first.`,
  'membership.versionMismatch': $localize`:@@problem.membership.versionMismatch:Someone else changed this member. We loaded the latest version. Review it and try again.`,
  'invitation.alreadyPending': $localize`:@@problem.invitation.alreadyPending:This e-mail address already has a pending invitation.`,
  'invitation.notFound': $localize`:@@problem.invitation.notFound:We couldn't find that invitation.`,
  'invitation.role.invalid': $localize`:@@problem.invitation.role.invalid:Choose Administrator or Member.`,
  'session.notFound': $localize`:@@problem.session.notFound:This session no longer exists.`,
  'account.notFound': $localize`:@@problem.account.notFound:We couldn't find that account.`,
  'account.self': $localize`:@@problem.account.self:You can't change your own account. Ask another platform administrator.`,
  'account.lastPlatformAdministrator': $localize`:@@problem.account.lastPlatformAdministrator:The platform needs at least one active platform administrator. Make someone else a platform administrator first.`,
  'account.versionMismatch': $localize`:@@problem.account.versionMismatch:Someone else changed this account. We loaded the latest version. Review it and try again.`,
  'platform.search.tooLong': $localize`:@@problem.platform.search.tooLong:Use 100 characters or fewer.`,
  'organization.notActive': $localize`:@@problem.organization.notActive:Only active organizations can be suspended.`,
  'organization.notSuspended': $localize`:@@problem.organization.notSuspended:This organization isn't suspended.`,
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
