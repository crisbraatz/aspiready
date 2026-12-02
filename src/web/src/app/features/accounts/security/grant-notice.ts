import { ProblemCode, problemMessage } from '../../../core/http/problem-messages';
import { passkeyUnsupportedMessage } from '../../../shared/passkeys/passkey-messages';
import { PasskeyStepOutcome } from './grant-ceremony';

export type GrantNotice =
  'cancelled' | 'unsupported' | 'expired' | { readonly problem: ProblemCode };

export function grantNoticeMessage(notice: GrantNotice | null): string | null {
  if (notice === null) {
    return null;
  }

  if (notice === 'cancelled') {
    return $localize`:@@totp.dialog.cancelled:Passkey confirmation was cancelled. Nothing was changed. Try again when ready.`;
  }

  if (notice === 'unsupported') {
    return passkeyUnsupportedMessage();
  }

  return notice === 'expired' ? problemMessage('grant.invalid') : problemMessage(notice.problem);
}

export function noticeOfPasskeyFailure(
  outcome: Exclude<PasskeyStepOutcome, 'granted' | 'codeRequired'>,
  ceremonyProblem: ProblemCode,
): GrantNotice {
  switch (outcome) {
    case 'cancelled':
    case 'unsupported':
      return outcome;
    case 'failed':
      return { problem: 'grant.ceremonyFailed' };
    case 'error':
      return { problem: ceremonyProblem };
  }
}
