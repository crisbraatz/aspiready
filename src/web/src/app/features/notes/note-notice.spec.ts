import { describe, expect, it } from 'vitest';

import { NoteNotice } from './note-notice';

describe('NoteNotice', () => {
  it('hands an announcement to the next page only once', () => {
    const notice = new NoteNotice();

    notice.announce('deleted');

    expect(notice.take()).toBe('deleted');
    expect(notice.take()).toBeNull();
  });

  it('keeps only the latest announcement', () => {
    const notice = new NoteNotice();

    notice.announce('created');
    notice.announce('gone');

    expect(notice.take()).toBe('gone');
  });
});
