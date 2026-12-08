import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

import { CategoryService } from './category';
import { environment } from '../../../environments/environment';

describe('CategoryService', () => {
  const base = `${environment.apiUrl}/categories`;
  let service: CategoryService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(CategoryService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('returns every category visible to the user', () => {
    const categories = [{ id: 'c1', name: 'Food', isGlobal: true }];
    let result: unknown;

    service.getCategories().subscribe((value) => (result = value));

    const req = http.expectOne(base);
    expect(req.request.method).toBe('GET');
    req.flush(categories);
    expect(result).toEqual(categories);
  });

  // Global and personal categories live under different resources, because only an
  // administrator may change the global ones. Each method must hit its own resource.
  const writes = [
    {
      name: 'createGlobalCategory',
      call: (s: CategoryService) => s.createGlobalCategory({ name: 'Food' }),
      method: 'POST',
      url: `${base}/global`,
      body: { name: 'Food' },
    },
    {
      name: 'createPersonalCategory',
      call: (s: CategoryService) => s.createPersonalCategory({ name: 'Hobby' }),
      method: 'POST',
      url: `${base}/personal`,
      body: { name: 'Hobby' },
    },
    {
      name: 'updateGlobalCategoryName',
      call: (s: CategoryService) => s.updateGlobalCategoryName('c1', { name: 'Groceries' }),
      method: 'PATCH',
      url: `${base}/global/c1/name`,
      body: { name: 'Groceries' },
    },
    {
      name: 'updatePersonalCategoryName',
      call: (s: CategoryService) => s.updatePersonalCategoryName('c2', { name: 'Games' }),
      method: 'PATCH',
      url: `${base}/personal/c2/name`,
      body: { name: 'Games' },
    },
    {
      name: 'deleteGlobalCategory',
      call: (s: CategoryService) => s.deleteGlobalCategory('c1'),
      method: 'DELETE',
      url: `${base}/global/c1`,
      body: null,
    },
    {
      name: 'deletePersonalCategory',
      call: (s: CategoryService) => s.deletePersonalCategory('c2'),
      method: 'DELETE',
      url: `${base}/personal/c2`,
      body: null,
    },
  ];

  for (const write of writes) {
    it(`${write.name} sends a ${write.method} to ${write.url.replace(base, '')}`, () => {
      write.call(service).subscribe();

      const req = http.expectOne(write.url);
      expect(req.request.method).toBe(write.method);
      expect(req.request.body).toEqual(write.body);
      req.flush(null);
    });
  }
});
