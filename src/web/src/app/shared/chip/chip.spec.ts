import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { Chip, ChipTone } from './chip';

@Component({
  imports: [Chip],
  template: '<app-chip [tone]="tone">Active</app-chip>',
})
class Host {
  tone: ChipTone = 'neutral';
}

describe('Chip', () => {
  it.each([
    ['neutral', 'text-muted'],
    ['primary', 'text-primary'],
    ['secondary', 'text-secondary'],
    ['success', 'text-success'],
    ['error', 'text-error'],
  ] as const)('renders the %s tone', (tone, expected) => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.tone = tone;
    fixture.detectChanges();

    const chip = (fixture.nativeElement as HTMLElement).querySelector('app-chip');

    expect(chip).not.toBeNull();

    expect(chip?.classList).toContain(expected);
    expect(chip?.classList).toContain('inline-block');
    expect(chip?.textContent).toBe('Active');
  });
});
