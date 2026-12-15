import { DOCUMENT } from '@angular/common';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';

export type AppearanceChoice = 'System' | 'Light' | 'Dark';

export type EffectiveScheme = 'light' | 'dark';

export const appearanceChoices: readonly AppearanceChoice[] = ['System', 'Light', 'Dark'];

const storageKey = 'aspiready-appearance';
const darkQuery = '(prefers-color-scheme: dark)';

@Injectable({ providedIn: 'root' })
export class Appearance {
  private readonly document = inject(DOCUMENT);
  private readonly query = this.document.defaultView?.matchMedia(darkQuery) ?? null;
  private readonly systemDark = signal(this.query?.matches ?? false);
  private readonly choiceSignal = signal<AppearanceChoice>(this.readStored());

  readonly choice = this.choiceSignal.asReadonly();
  readonly effective = computed<EffectiveScheme>(() => {
    switch (this.choiceSignal()) {
      case 'Light':
        return 'light';
      case 'Dark':
        return 'dark';
      case 'System':
        return this.systemDark() ? 'dark' : 'light';
    }
  });

  constructor() {
    this.paint(this.choiceSignal());

    const onChange = (event: MediaQueryListEvent): void => {
      this.systemDark.set(event.matches);
    };

    this.query?.addEventListener('change', onChange);
    inject(DestroyRef).onDestroy(() => {
      this.query?.removeEventListener('change', onChange);
    });
  }

  select(choice: AppearanceChoice): void {
    this.choiceSignal.set(choice);
    this.paint(choice);
    this.storage()?.setItem(storageKey, choice);
  }

  private paint(choice: AppearanceChoice): void {
    this.document.documentElement.style.colorScheme = colorSchemeOf(choice);
  }

  private readStored(): AppearanceChoice {
    const stored = this.storage()?.getItem(storageKey);

    return appearanceChoices.find((choice) => choice === stored) ?? 'System';
  }

  private storage(): Storage | null {
    try {
      return this.document.defaultView?.localStorage ?? null;
    } catch {
      return null;
    }
  }
}

function colorSchemeOf(choice: AppearanceChoice): string {
  switch (choice) {
    case 'Light':
      return 'light';
    case 'Dark':
      return 'dark';
    case 'System':
      return 'light dark';
  }
}
