import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { PRODUCT_NAME } from '../../../core/brand/product-name';
import { problemDetailsInterceptor } from '../../../core/http/problem-details-interceptor';
import { TotpManagement } from './totp-management';

const enrollment = {
  qrCode: 'data:image/svg+xml;base64,PHN2Zz48L3N2Zz4=',
  manualKey: 'ABCD EFGH',
  issuer: PRODUCT_NAME.display,
  accountLabel: 'ana@example.test',
};

describe('TotpManagement', () => {
  let controller: HttpTestingController;
  let management: TotpManagement;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    controller = TestBed.inject(HttpTestingController);
    management = TestBed.inject(TotpManagement);
  });

  afterEach(() => {
    controller.verify();
  });

  function answer(url: string, body: object | null, status: number): void {
    controller.expectOne(url).flush(body, { status, statusText: 'Status' });
  }

  describe('startEnrollment', () => {
    const url = '/api/account/totp/enrollment';

    it('returns the enrollment for the grant', async () => {
      const result = management.startEnrollment('grant-1');
      const request = controller.expectOne(url);
      request.flush(enrollment);

      expect(request.request.body).toEqual({ grantId: 'grant-1' });
      expect(await result).toEqual({ kind: 'started', enrollment });
    });

    it.each(['grant.invalid', 'grant.required'])('reports %s as expired', async (code) => {
      const result = management.startEnrollment('grant-1');
      answer(url, { code }, 403);

      expect(await result).toEqual({ kind: 'expired' });
    });

    it('reports another problem with its code', async () => {
      const result = management.startEnrollment('grant-1');
      answer(url, { code: 'totp.alreadyEnabled' }, 409);

      expect(await result).toEqual({ kind: 'failed', problemCode: 'totp.alreadyEnabled' });
    });
  });

  describe('confirmEnrollment', () => {
    const url = '/api/account/totp/enrollment/confirmation';

    it('sends the grant and the code without spaces', async () => {
      const result = management.confirmEnrollment('grant-1', '123 456');
      const request = controller.expectOne(url);
      request.flush(null, { status: 204, statusText: 'No Content' });

      expect(request.request.body).toEqual({ grantId: 'grant-1', code: '123456' });
      expect(await result).toEqual({ kind: 'enabled' });
    });

    it('reports a wrong code', async () => {
      const result = management.confirmEnrollment('grant-1', '000000');
      answer(url, { code: 'totp.codeInvalid' }, 400);

      expect(await result).toEqual({ kind: 'wrong' });
    });

    it('reports a bad format', async () => {
      const result = management.confirmEnrollment('grant-1', '1');
      answer(url, { code: 'validation.failed', errors: { code: ['totp.code.format'] } }, 400);

      expect(await result).toEqual({ kind: 'format' });
    });

    it('reports an expired grant', async () => {
      const result = management.confirmEnrollment('grant-1', '000000');
      answer(url, { code: 'grant.invalid' }, 403);

      expect(await result).toEqual({ kind: 'expired' });
    });

    it('reports another problem with its code', async () => {
      const result = management.confirmEnrollment('grant-1', '000000');
      answer(url, { code: 'rateLimit.exceeded' }, 429);

      expect(await result).toEqual({ kind: 'failed', problemCode: 'rateLimit.exceeded' });
    });
  });

  describe('disable', () => {
    const url = '/api/account/totp/disable';

    it('sends the grant', async () => {
      const result = management.disable('grant-1');
      const request = controller.expectOne(url);
      request.flush(null, { status: 204, statusText: 'No Content' });

      expect(request.request.body).toEqual({ grantId: 'grant-1' });
      expect(await result).toEqual({ kind: 'disabled' });
    });

    it('reports an expired grant', async () => {
      const result = management.disable('grant-1');
      answer(url, { code: 'grant.invalid' }, 403);

      expect(await result).toEqual({ kind: 'expired' });
    });

    it('reports another problem with its code', async () => {
      const result = management.disable('grant-1');
      answer(url, { code: 'totp.notEnabled' }, 409);

      expect(await result).toEqual({ kind: 'failed', problemCode: 'totp.notEnabled' });
    });
  });
});
