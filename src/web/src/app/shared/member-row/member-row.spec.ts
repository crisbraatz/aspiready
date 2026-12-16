import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { describe, expect, it } from 'vitest';

import { MemberRow } from './member-row';
import { emailParts, MemberRowData } from './member-row-data';

const member: MemberRowData = {
  accountId: 'account-1',
  name: 'Ana Beatriz',
  email: 'ana.beatriz@example.com',
  emailParts: emailParts('ana.beatriz@example.com'),
  link: ['/platform', 'accounts', 'account-1'],
};

const withPhoto: MemberRowData = { ...member, photoVersion: 'abc' };

@Component({
  imports: [MemberRow],
  template: `
    <app-member-row id="plain" [member]="member">
      <span class="chip">Active</span>
    </app-member-row>
    <app-member-row id="with-photo" [member]="withPhoto" />
    <app-member-row id="with-meta" [member]="member">
      <span rowMeta class="meta">Created 3 Dec</span>
    </app-member-row>
  `,
})
class Host {
  readonly member = member;
  readonly withPhoto = withPhoto;
}

function rowOf(root: HTMLElement, id: string): HTMLElement {
  const row = root.querySelector<HTMLElement>(`#${id}`);

  if (row === null) {
    throw new Error(`Row ${id} was not rendered`);
  }

  return row;
}

describe('MemberRow', () => {
  function render(): HTMLElement {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();

    return fixture.nativeElement as HTMLElement;
  }

  it('links the row to the given route and shows the name and the e-mail in breakable parts', () => {
    const row = rowOf(render(), 'plain');

    expect(row.querySelector('a')?.getAttribute('href')).toBe('/platform/accounts/account-1');
    expect(row.textContent).toContain('Ana Beatriz');
    expect(row.textContent).toContain('ana.beatriz@example.com');
    expect(row.querySelectorAll('wbr')).toHaveLength(member.emailParts.length);
  });

  it('projects content beside the name', () => {
    expect(rowOf(render(), 'plain').querySelector('.chip')?.textContent).toBe('Active');
  });

  it('projects the row meta in its own column', () => {
    const meta = rowOf(render(), 'with-meta').querySelector('.meta');

    expect(meta?.textContent).toBe('Created 3 Dec');
    expect(meta?.parentElement?.classList).toContain('lg:shrink-0');
  });

  it('hides the meta column when the row has no meta', () => {
    const column = rowOf(render(), 'plain').querySelector('.lg\\:shrink-0');

    expect(column?.childNodes).toHaveLength(0);
    expect(column?.classList).toContain('empty:hidden');
  });

  it('shows the photo of the account when it has one and the initials otherwise', () => {
    const root = render();

    expect(rowOf(root, 'with-photo').querySelector('img')?.getAttribute('src')).toBe(
      '/api/accounts/account-1/photo?v=abc',
    );
    expect(rowOf(root, 'plain').querySelector('img')).toBeNull();
    expect(
      rowOf(root, 'plain')
        .querySelector('app-avatar [data-initials]')
        ?.getAttribute('data-initials'),
    ).toBe('AB');
  });
});
