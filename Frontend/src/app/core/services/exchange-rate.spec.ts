import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { ExchangeRateService } from './exchange-rate';
import { CurrencyCode } from '../enums/currency-code';
import { environment } from '../../../environments/environment';

describe('ExchangeRateService', () => {
  const base = `${environment.apiUrl}/exchange-rates`;
  let service: ExchangeRateService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ExchangeRateService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('asks for the rate of the two numeric currency codes on the date', () => {
    const suggestion = { rate: 0.0025, date: '2026-12-04' };
    let received: unknown;

    service
      .getExchangeRate(CurrencyCode.Huf, CurrencyCode.Eur, '2026-12-06')
      .subscribe((r) => (received = r));

    const req = http.expectOne(
      (r) =>
        r.url === base &&
        r.params.get('from') === String(CurrencyCode.Huf) &&
        r.params.get('to') === String(CurrencyCode.Eur) &&
        r.params.get('date') === '2026-12-06',
    );
    expect(req.request.method).toBe('GET');
    req.flush(suggestion);
    expect(received).toEqual(suggestion);
  });
});
