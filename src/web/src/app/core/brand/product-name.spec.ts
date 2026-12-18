import { describe, expect, it } from 'vitest';

import { createProductNameVariants, PRODUCT_NAME } from './product-name';

describe('createProductNameVariants', () => {
  it('derives all seven variants for a single lowercase word', () => {
    expect(createProductNameVariants('northwind')).toEqual({
      display: 'northwind',
      lower: 'northwind',
      upper: 'NORTHWIND',
      title: 'Northwind',
      snakeCase: 'northwind',
      kebabCase: 'northwind',
      pascalCase: 'Northwind',
    });
  });

  it('derives all seven variants for a multi-word name and collapses ASCII spaces', () => {
    expect(createProductNameVariants('  Acme   Portal  ')).toEqual({
      display: 'Acme Portal',
      lower: 'acme portal',
      upper: 'ACME PORTAL',
      title: 'Acme Portal',
      snakeCase: 'acme_portal',
      kebabCase: 'acme-portal',
      pascalCase: 'AcmePortal',
    });
  });

  it('splits hyphens, underscores, camelCase, digits, and acronym boundaries', () => {
    expect(createProductNameVariants('acme-portal_v2')).toEqual({
      display: 'acme-portal_v2',
      lower: 'acme-portal_v2',
      upper: 'ACME-PORTAL_V2',
      title: 'Acme Portal V2',
      snakeCase: 'acme_portal_v2',
      kebabCase: 'acme-portal-v2',
      pascalCase: 'AcmePortalV2',
    });

    expect(createProductNameVariants('HTTPServer')).toEqual({
      display: 'HTTPServer',
      lower: 'httpserver',
      upper: 'HTTPSERVER',
      title: 'Http Server',
      snakeCase: 'http_server',
      kebabCase: 'http-server',
      pascalCase: 'HttpServer',
    });

    expect(createProductNameVariants('api2Client')).toEqual({
      display: 'api2Client',
      lower: 'api2client',
      upper: 'API2CLIENT',
      title: 'Api2 Client',
      snakeCase: 'api2_client',
      kebabCase: 'api2-client',
      pascalCase: 'Api2Client',
    });
  });

  it.each([
    '',
    '   ',
    '\t\n',
    'Acme\tPortal',
    '---',
    '___',
    '-Acme',
    '_Acme',
    '123Acme',
    'Acme!',
    'Café',
    'Acme\u00A0Portal',
  ])('rejects invalid product name %j', (invalid) => {
    expect(() => createProductNameVariants(invalid)).toThrow();
  });

  it('matches the generated PRODUCT_NAME constant', () => {
    expect(createProductNameVariants(PRODUCT_NAME.display)).toEqual(PRODUCT_NAME);
  });
});
