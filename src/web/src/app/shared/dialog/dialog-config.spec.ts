import { describe, expect, it } from 'vitest';

import { dialogConfig } from './dialog-config';

describe('dialogConfig', () => {
  it('sizes the dialog at 480 px with the slow motion duration and focuses the heading', () => {
    expect(dialogConfig()).toMatchObject({
      width: '480px',
      maxWidth: 'calc(100vw - 32px)',
      enterAnimationDuration: 280,
      exitAnimationDuration: 280,
      autoFocus: 'first-heading',
    });
  });

  it('returns a new configuration each time', () => {
    expect(dialogConfig()).not.toBe(dialogConfig());
  });
});
