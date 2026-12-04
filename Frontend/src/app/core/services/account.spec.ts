import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { AccountService } from './account';
import { CurrencyCode } from '../enums/currency-code';
import { environment } from '../../../environments/environment';

describe('AccountService', () => {
  const base = `${environment.apiUrl}/accounts`;
  let service: AccountService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AccountService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('creates an account with a POST of the request body', () => {
    const request = { name: 'Wallet', balance: 100, currencyCode: CurrencyCode.Huf };

    service.createAccount(request).subscribe();

    const req = http.expectOne(base);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush(null);
  });

  it('returns the accounts of the user', () => {
    const accounts = [
      { id: 'a1', name: 'Wallet', calculatedBalance: 10, currencyCode: CurrencyCode.Eur },
    ];
    let result: unknown;

    service.getAccounts().subscribe((value) => (result = value));

    const req = http.expectOne(base);
    expect(req.request.method).toBe('GET');
    req.flush(accounts);
    expect(result).toEqual(accounts);
  });

  it('updates the name of an account with a PATCH to its name resource', () => {
    service.updateAccountName('a1', { name: 'Savings' }).subscribe();

    const req = http.expectOne(`${base}/a1/name`);
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ name: 'Savings' });
    req.flush(null);
  });

  it('deletes an account by its id', () => {
    service.deleteAccount('a1').subscribe();

    const req = http.expectOne(`${base}/a1`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });
});
