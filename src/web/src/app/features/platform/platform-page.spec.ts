import { describe, expect, it } from 'vitest';

import { platformPageOf, platformPageSize } from './platform-page';

describe('platformPageOf', () => {
  it('keeps the items and converts the paging numbers sent as text', () => {
    expect(platformPageOf({ items: ['a'], page: '2', total: '41' })).toEqual({
      items: ['a'],
      page: 2,
      total: 41,
    });
  });

  it('pages by twenty', () => {
    expect(platformPageSize).toBe(20);
  });
});
