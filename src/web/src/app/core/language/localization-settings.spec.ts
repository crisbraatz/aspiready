import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';

import { LocalizationSettingsResponse } from '../../api/generated/model';
import { LocalizationSettings } from './localization-settings';

describe('LocalizationSettings', () => {
  function setUp(): { service: LocalizationSettings; controller: HttpTestingController } {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    return {
      service: TestBed.inject(LocalizationSettings),
      controller: TestBed.inject(HttpTestingController),
    };
  }

  it('loads the settings from /api/localization', async () => {
    const { service, controller } = setUp();
    const response: LocalizationSettingsResponse = {
      mode: 'multi',
      languages: ['en', 'pt-BR', 'es'],
      defaultLanguage: 'en',
    };

    TestBed.tick();
    controller.expectOne('/api/localization').flush(response);
    await TestBed.inject(ApplicationRef).whenStable();

    expect(service.settings.value()).toEqual(response);
    expect(service.mode()).toBe('multi');
  });

  it('falls back to single mode before the settings arrive', () => {
    const { service } = setUp();

    expect(service.mode()).toBe('single');
  });
});
