import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it } from 'vitest';

import { CurrentUrl } from './current-url';

@Component({ template: '' })
class Blank {}

describe('CurrentUrl', () => {
  it('follows the url after redirects when a navigation ends', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'old', redirectTo: 'new' },
          { path: 'new', component: Blank },
        ]),
      ],
    });
    const currentUrl = TestBed.inject(CurrentUrl);

    await TestBed.inject(Router).navigateByUrl('/old?tab=1');

    expect(currentUrl.value()).toBe('/new?tab=1');
  });
});
