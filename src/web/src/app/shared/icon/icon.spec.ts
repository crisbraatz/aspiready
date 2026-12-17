import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { Icon, IconName } from './icon';

const shellIcons: readonly IconName[] = [
  'menu',
  'home',
  'group',
  'settings',
  'apartment',
  'manageAccounts',
  'leftPanelClose',
  'leftPanelOpen',
  'unfoldMore',
  'lightMode',
  'darkMode',
  'contrast',
  'logout',
  'tune',
  'shield',
  'adminPanelSettings',
  'arrowBack',
  'close',
  'check',
  'stickyNote',
  'info',
  'moreVert',
  'schedule',
];

describe('Icon', () => {
  it('draws the chosen icon and hides it from assistive technology', async () => {
    const fixture = TestBed.createComponent(Icon);
    fixture.componentRef.setInput('name', 'chevronRight');
    await fixture.whenStable();

    const svg = (fixture.nativeElement as HTMLElement).querySelector('svg');

    expect(svg?.getAttribute('aria-hidden')).toBe('true');
    expect(svg?.querySelector('path')?.getAttribute('d')).toContain('M10 6');
  });

  it.each(shellIcons)('draws the %s icon from its own path', async (name) => {
    const fixture = TestBed.createComponent(Icon);
    fixture.componentRef.setInput('name', name);
    await fixture.whenStable();

    const path = (fixture.nativeElement as HTMLElement).querySelector('path');

    expect(path?.getAttribute('d')).toMatch(/^[Mm]/);
  });
});
