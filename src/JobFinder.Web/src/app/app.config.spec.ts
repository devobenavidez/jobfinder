import { DatePipe } from '@angular/common';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { appConfig } from './app.config';

describe('appConfig', () => {
  it('formats dates in Spanish', () => {
    TestBed.configureTestingModule({ providers: appConfig.providers });

    const locale = TestBed.inject(LOCALE_ID);

    expect(locale).toBe('es');
    expect(new DatePipe(locale).transform('2026-12-06T22:02:07Z', 'medium', 'UTC')).toBe(
      '6 dic 2026, 22:02:07',
    );
  });
});
