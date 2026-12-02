import { afterNextRender, Directive, ElementRef, inject } from '@angular/core';

@Directive({
  selector: '[appFocusOnRender]',
  host: { tabindex: '-1', class: 'outline-none' },
})
export class FocusOnRender {
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);

  private readonly focusAfterRender = afterNextRender(() => {
    this.element.nativeElement.focus({ preventScroll: true });
  });
}
