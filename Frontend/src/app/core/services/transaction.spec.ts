import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { TransactionService } from './transaction';
import { Unit } from '../enums/unit';
import { environment } from '../../../environments/environment';

describe('TransactionService', () => {
  const base = `${environment.apiUrl}/transactions`;
  let service: TransactionService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(TransactionService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('creates a transaction with a POST of the request body', () => {
    const request = {
      occurredAt: '2026-12-01T00:00:00.000Z',
      categoryId: 'c1',
      fromAccountId: 'a1',
      toAccountId: null,
      exchangeRate: null,
      items: [{ itemId: 'i1', totalPrice: 990, amount: 1, unit: Unit.Liter }],
    };

    service.createTransaction(request).subscribe();

    const req = http.expectOne(base);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush(null);
  });

  it('filters the transactions by account with the accountId query parameter', () => {
    service.getTransactions('a1').subscribe();

    const req = http.expectOne((r) => r.url === base);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('accountId')).toBe('a1');
    expect(req.request.params.has('itemId')).toBe(false);
    req.flush([]);
  });

  it('filters the transactions by item with the itemId query parameter', () => {
    service.getTransactionsByItem('i1').subscribe();

    const req = http.expectOne((r) => r.url === base);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('itemId')).toBe('i1');
    expect(req.request.params.has('accountId')).toBe(false);
    req.flush([]);
  });

  it('deletes a whole transaction by its id', () => {
    service.deleteTransaction('t1').subscribe();

    const req = http.expectOne(`${base}/t1`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });

  it('deletes a single item of a transaction', () => {
    service.deleteTransactionItem('t1', 'i1').subscribe();

    const req = http.expectOne(`${base}/t1/items/i1`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });
});
