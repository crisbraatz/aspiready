import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { StepProgress } from './step-progress';

describe('StepProgress', () => {
  async function render(current: number): Promise<HTMLElement> {
    await TestBed.configureTestingModule({ imports: [StepProgress] }).compileComponents();
    const fixture = TestBed.createComponent(StepProgress);
    fixture.componentRef.setInput('current', current);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('announces the step as text', async () => {
    const host = await render(2);

    expect(host.textContent).toContain('Step 2 of 3');
  });

  it('hides the decorative bar from assistive technology', async () => {
    const host = await render(2);

    const bar = host.querySelector('[aria-hidden="true"]');

    expect(bar?.children).toHaveLength(3);
  });

  it('marks the done and current segments', async () => {
    const host = await render(2);

    const filled = host.querySelectorAll('.bg-primary');

    expect(filled).toHaveLength(2);
  });
});
