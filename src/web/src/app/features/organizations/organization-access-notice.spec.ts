import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';

import { OrganizationAccessNotice } from './organization-access-notice';

describe('OrganizationAccessNotice', () => {
  it('gives an announced notice once and only to the page that asks for its kind', () => {
    const notice = TestBed.inject(OrganizationAccessNotice);

    notice.announce('lostAccess');

    expect(notice.take('removed')).toBe(false);
    expect(notice.take('lostAccess')).toBe(true);
    expect(notice.take('lostAccess')).toBe(false);
  });

  it('announces the lost access and sends the person to My organizations', async () => {
    const notice = TestBed.inject(OrganizationAccessNotice);
    const navigate = vi.fn<Router['navigate']>().mockResolvedValue(true);

    await notice.leave({ navigate } as unknown as Router);

    expect(navigate).toHaveBeenCalledExactlyOnceWith(['/organizations'], { replaceUrl: true });
    expect(notice.take('lostAccess')).toBe(true);
  });
});
