import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';

@Component({
  selector: 'app-skip-link',
  templateUrl: './skip-link.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'contents' },
})
export class SkipLink {
  private readonly document = inject(DOCUMENT);

  readonly target = input('main-content');

  protected skipToContent(event: Event): void {
    event.preventDefault();
    this.document.getElementById(this.target())?.focus();
  }
}
