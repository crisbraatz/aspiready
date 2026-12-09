import { computed, ElementRef, inject, Injector, Signal, signal } from '@angular/core';
import { MatInput } from '@angular/material/input';

import { ProblemCode } from '../../core/http/problem-messages';
import { focusHeadingAfterRender } from '../focus-on-render/focus-heading-after-render';
import { TotpCodeForm } from '../totp-code/totp-code';
import { GrantCeremony } from './grant-ceremony';
import { GrantNotice, grantNoticeMessage, noticeOfPasskeyFailure } from './grant-notice';

export type GrantStep = 'passkey' | 'code';

export type GrantedOutcome = 'done' | 'expired' | { readonly problem: ProblemCode };

export interface GrantStepsOptions {
  readonly action: string;
  readonly resourceId?: string;
  readonly code: TotpCodeForm;
  readonly heading: Signal<ElementRef<HTMLElement>>;
  readonly codeInput: Signal<MatInput | undefined>;
  readonly onGranted: (grantId: string) => Promise<GrantedOutcome>;
}

export class GrantSteps<Next extends string = never> {
  private readonly ceremony = inject(GrantCeremony);
  private readonly injector = inject(Injector);
  private readonly options: GrantStepsOptions;

  private readonly stepSignal = signal<GrantStep | Next>('passkey');
  private readonly busySignal = signal(false);

  readonly step = this.stepSignal.asReadonly();
  readonly busy = this.busySignal.asReadonly();
  readonly notice = signal<GrantNotice | null>(null);
  readonly noticeMessage = computed(() => grantNoticeMessage(this.notice()));
  readonly attemptsRemaining = this.ceremony.attemptsRemaining;

  constructor(options: GrantStepsOptions) {
    this.options = options;
    this.ceremony.prepare(options.action, options.resourceId);
  }

  async usePasskey(): Promise<void> {
    if (this.busySignal()) {
      return;
    }

    this.busySignal.set(true);
    this.notice.set(null);
    const outcome = await this.ceremony.start(this.options.action, this.options.resourceId);

    switch (outcome) {
      case 'codeRequired':
        this.moveTo('code');
        break;
      case 'granted':
        await this.finishGrant();
        break;
      default:
        this.notice.set(noticeOfPasskeyFailure(outcome, this.ceremony.problemCode()));
    }

    this.busySignal.set(false);
  }

  submitCode(): void {
    if (this.busySignal()) {
      return;
    }

    this.options.code.submit(async () => {
      this.busySignal.set(true);
      await this.checkCode();
      this.busySignal.set(false);
    });
  }

  retryTyping(problem: 'totp.codeInvalid' | 'totp.code.format'): void {
    this.options.code.rejectWith(problem);
    this.options.codeInput()?.focus();
  }

  restart(): void {
    this.ceremony.reset();
    this.ceremony.prepare(this.options.action, this.options.resourceId);
    this.options.code.reset();
    this.notice.set('expired');
    this.moveTo('passkey');
  }

  moveTo(step: GrantStep | Next): void {
    this.stepSignal.set(step);
    focusHeadingAfterRender(this.injector, this.options.heading);
  }

  private async checkCode(): Promise<void> {
    const outcome = await this.ceremony.submitCode(this.options.code.model().code);

    switch (outcome) {
      case 'granted':
        await this.finishGrant();
        return;
      case 'wrong':
        this.retryTyping('totp.codeInvalid');
        return;
      case 'format':
        this.retryTyping('totp.code.format');
        return;
      case 'expired':
        this.restart();
        return;
      case 'error':
        this.notice.set({ problem: this.ceremony.problemCode() });
    }
  }

  private async finishGrant(): Promise<void> {
    const grantId = this.ceremony.grantId();
    const outcome = grantId === null ? 'expired' : await this.options.onGranted(grantId);

    if (outcome === 'expired') {
      this.restart();
      return;
    }

    if (outcome !== 'done') {
      this.notice.set(outcome);
    }
  }
}
