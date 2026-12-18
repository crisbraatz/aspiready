import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';

import { PRODUCT_NAME } from '../../../../core/brand/product-name';
import { FocusOnRender } from '../../../../shared/focus-on-render/focus-on-render';
import { InvitationLinkState } from '../invitation-acceptance';

type PendingLinkState = Exclude<InvitationLinkState, 'ready'>;

@Component({
  imports: [FocusOnRender, MatButtonModule, MatProgressBarModule],
  selector: 'app-invitation-state',
  templateUrl: './invitation-state.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'flex flex-col gap-4', '[attr.aria-busy]': 'busy()' },
})
export class InvitationState {
  readonly kind = input.required<PendingLinkState>();
  readonly retryAfterSeconds = input<number | null>(null);
  readonly retry = output();

  protected readonly productName = PRODUCT_NAME.display;
  protected readonly busy = computed(() => this.kind() === 'loading');
  protected readonly retryMinutes = computed(() =>
    Math.max(1, Math.ceil((this.retryAfterSeconds() ?? 0) / 60)),
  );
}
