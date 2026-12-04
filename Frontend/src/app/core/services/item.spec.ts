import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { ItemService } from './item';
import { UnitCategory } from '../enums/unit-category';
import { environment } from '../../../environments/environment';

describe('ItemService', () => {
  const base = `${environment.apiUrl}/items`;
  let service: ItemService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ItemService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('creates an item with a POST of the request body', () => {
    const request = { name: 'Milk', unitCategory: UnitCategory.Volume };

    service.createItem(request).subscribe();

    const req = http.expectOne(base);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(request);
    req.flush(null);
  });

  it('returns the items of the user', () => {
    const items = [{ id: 'i1', name: 'Milk', unitCategory: UnitCategory.Volume }];
    let result: unknown;

    service.getItems().subscribe((value) => (result = value));

    const req = http.expectOne(base);
    expect(req.request.method).toBe('GET');
    req.flush(items);
    expect(result).toEqual(items);
  });

  it('updates the name of an item with a PATCH to its name resource', () => {
    service.updateItemName('i1', { name: 'Oat milk' }).subscribe();

    const req = http.expectOne(`${base}/i1/name`);
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ name: 'Oat milk' });
    req.flush(null);
  });

  it('deletes an item by its id', () => {
    service.deleteItem('i1').subscribe();

    const req = http.expectOne(`${base}/i1`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });
});
