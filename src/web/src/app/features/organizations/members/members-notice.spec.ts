import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { MembersNotice } from './members-notice';

describe('MembersNotice', () => {
  it('gives an announced notice once and only to the page that asks for its kind', () => {
    const notice = TestBed.inject(MembersNotice);

    notice.announce('lostAccess');

    expect(notice.take('removed')).toBe(false);
    expect(notice.take('lostAccess')).toBe(true);
    expect(notice.take('lostAccess')).toBe(false);
  });
});
