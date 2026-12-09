import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

import { RateLimitNotice } from '../rate-limit-notice/rate-limit-notice';

@Component({
  imports: [RateLimitNotice],
  selector: 'app-dialog-feedback',
  templateUrl: './dialog-feedback.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
})
export class DialogFeedback {
  readonly busy = input(false);
  readonly busyText = input.required<string>();
  readonly rateLimitSeconds = input<number | null>(null);
  readonly failure = input<string | null>(null);
  readonly rateLimitElapsed = output();
}
