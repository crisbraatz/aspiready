import { Clipboard } from '@angular/cdk/clipboard';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { describe, expect, it, vi } from 'vitest';

import { TotpEnrollmentResponse } from '../../api/generated/model';
import { PRODUCT_NAME } from '../../core/brand/product-name';
import { TotpEnrollmentDetails } from './totp-enrollment-details';

const enrollment: TotpEnrollmentResponse = {
  qrCode: 'data:image/svg+xml;base64,AAAA',
  manualKey: 'ABCD EFGH IJKL MNOP',
  issuer: PRODUCT_NAME.display,
  accountLabel: 'ana@example.org',
};

describe('TotpEnrollmentDetails', () => {
  async function render(copyResult = true): Promise<{
    element: HTMLElement;
    copy: ReturnType<typeof vi.fn>;
    copyButton: () => Promise<MatButtonHarness>;
  }> {
    const copy = vi.fn(() => copyResult);
    TestBed.configureTestingModule({ providers: [{ provide: Clipboard, useValue: { copy } }] });
    const fixture = TestBed.createComponent(TotpEnrollmentDetails);
    fixture.componentRef.setInput('enrollment', enrollment);
    await fixture.whenStable();
    const loader = TestbedHarnessEnvironment.loader(fixture);

    return {
      element: fixture.nativeElement as HTMLElement,
      copy,
      copyButton: () => loader.getHarness(MatButtonHarness.with({ text: 'Copy key' })),
    };
  }

  it('shows the QR code with a text alternative', async () => {
    const { element } = await render();

    const image = element.querySelector('img');

    expect(image?.getAttribute('src')).toBe(enrollment.qrCode);
    expect(image?.getAttribute('alt')).toBe('QR code for your authenticator app');
  });

  it('shows the key in groups of four and the account label', async () => {
    const { element } = await render();

    const groups = Array.from(element.querySelectorAll('p.font-mono span')).map(
      (span) => span.textContent,
    );

    expect(groups).toEqual(['ABCD', 'EFGH', 'IJKL', 'MNOP']);
    expect(element.textContent).toContain('Account: ana@example.org');
  });

  it('copies the key without spaces and announces it', async () => {
    const { element, copy, copyButton } = await render();

    await (await copyButton()).click();

    expect(copy).toHaveBeenCalledExactlyOnceWith('ABCDEFGHIJKLMNOP');
    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('Key copied.');
  });

  it('says nothing when the copy fails', async () => {
    const { element, copyButton } = await render(false);

    await (await copyButton()).click();

    expect(element.querySelector('[role="status"]')?.textContent.trim()).toBe('');
  });
});
