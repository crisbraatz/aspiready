import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { SupportContactsResponse } from '../../api/generated/model';
import { SupportContacts } from './support-contacts';

describe('SupportContacts', () => {
  async function render(contacts: SupportContactsResponse): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(SupportContacts);
    fixture.componentRef.setInput('contacts', contacts);
    await fixture.whenStable();

    return fixture.nativeElement as HTMLElement;
  }

  it('always starts with the fixed lead sentence', async () => {
    const element = await render({ email: null, link: null, message: null });

    expect(element.querySelector('p')?.textContent.trim()).toBe(
      'To get back into your account, contact the people who run this site.',
    );
  });

  it('shows the message, the e-mail as a mailto link and the address as an external link', async () => {
    const element = await render({
      email: 'help@example.org',
      link: 'https://help.example.org/recovery',
      message: 'Call us on weekdays.',
    });

    expect(element.textContent).toContain('Call us on weekdays.');
    const mail = element.querySelector('a[href^="mailto:"]');
    expect(mail?.getAttribute('href')).toBe('mailto:help@example.org');
    expect(mail?.textContent.trim()).toBe('help@example.org');
    const external = element.querySelector('a[target="_blank"]');
    expect(external?.getAttribute('href')).toBe('https://help.example.org/recovery');
    expect(external?.getAttribute('rel')).toBe('noopener noreferrer');
    expect(element.textContent).not.toContain('Contact the administrator of this installation.');
  });

  it('shows only the e-mail when no address is configured', async () => {
    const element = await render({ email: 'help@example.org', link: null, message: null });

    expect(element.querySelectorAll('a')).toHaveLength(1);
    expect(element.querySelector('a[target="_blank"]')).toBeNull();
  });

  it('shows only the address when no e-mail is configured', async () => {
    const element = await render({
      email: null,
      link: 'https://help.example.org',
      message: null,
    });

    expect(element.querySelectorAll('a')).toHaveLength(1);
    expect(element.querySelector('a[href^="mailto:"]')).toBeNull();
  });

  it('falls back to the administrator when neither an e-mail nor an address is configured', async () => {
    const element = await render({ email: null, link: null, message: null });

    expect(element.textContent).toContain('Contact the administrator of this installation.');
    expect(element.querySelector('a')).toBeNull();
  });

  it('keeps the configured message beside the fallback', async () => {
    const element = await render({ email: null, link: null, message: 'Ask at the front desk.' });

    expect(element.textContent).toContain('Ask at the front desk.');
    expect(element.textContent).toContain('Contact the administrator of this installation.');
  });

  it('lets a long address break instead of overflowing', async () => {
    const element = await render({
      email: 'bartholomew.fitzgerald@northwind-industries-holdings.example.com',
      link: 'https://support.northwind-industries-holdings.example.com/help/account-recovery/start',
      message: null,
    });

    const values = Array.from(element.querySelectorAll('dd'));

    expect(values).toHaveLength(2);
    expect(values.every((value) => value.classList.contains('break-all'))).toBe(true);
  });
});
