import { afterNextRender, ElementRef, Injector, Signal } from '@angular/core';

export function focusHeadingAfterRender(
  injector: Injector,
  heading: Signal<ElementRef<HTMLElement>>,
): void {
  afterNextRender(
    () => {
      heading().nativeElement.focus({ preventScroll: true });
    },
    { injector },
  );
}
