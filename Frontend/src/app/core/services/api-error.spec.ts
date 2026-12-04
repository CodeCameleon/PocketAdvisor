import { TestBed } from '@angular/core/testing';
import { FormArray, FormControl, FormGroup } from '@angular/forms';
import { beforeEach, describe, expect, it } from 'vitest';

import { ApiErrorService } from './api-error';
import { httpError } from '../../../testing/test-helpers';

describe('ApiErrorService', () => {
  let service: ApiErrorService;
  let form: FormGroup;

  beforeEach(() => {
    service = TestBed.inject(ApiErrorService);
    form = new FormGroup({
      name: new FormControl(''),
      categoryId: new FormControl(''),
      items: new FormArray([
        new FormGroup({ itemId: new FormControl(''), totalPrice: new FormControl(0) }),
        new FormGroup({ itemId: new FormControl(''), totalPrice: new FormControl(0) }),
      ]),
    });
  });

  function itemControl(index: number, name: string) {
    return (form.get('items') as FormArray).at(index).get(name)!;
  }

  it('returns the conflict message on 409 and leaves the controls alone', () => {
    const message = service.applyErrors(httpError(409, { errors: { Name: ['Taken.'] } }), form);

    expect(message).toBe('A conflict occurred. This resource may already exist.');
    expect(form.get('name')!.errors).toBeNull();
  });

  it('returns the rate limit message on 429', () => {
    expect(service.applyErrors(httpError(429), form)).toBe(
      'Too many requests. Please wait a moment and try again.',
    );
  });

  it('puts a field error on the control whose camelCase name matches the PascalCase key', () => {
    const message = service.applyErrors(
      httpError(400, { errors: { CategoryId: ['The category does not exist.'] } }),
      form,
    );

    expect(form.get('categoryId')!.errors).toEqual({
      serverError: 'The category does not exist.',
    });
    expect(message).toBe('');
  });

  it('uses only the first message of a field', () => {
    service.applyErrors(httpError(400, { errors: { Name: ['First.', 'Second.'] } }), form);

    expect(form.get('name')!.errors).toEqual({ serverError: 'First.' });
  });

  it('puts an indexed error on the control of the matching array row', () => {
    service.applyErrors(
      httpError(400, { errors: { 'Items[1].TotalPrice': ['Must be positive.'] } }),
      form,
    );

    expect(itemControl(1, 'totalPrice').errors).toEqual({ serverError: 'Must be positive.' });
    expect(itemControl(0, 'totalPrice').errors).toBeNull();
  });

  it('returns an indexed error as a general message when the row does not exist', () => {
    const message = service.applyErrors(
      httpError(400, { errors: { 'Items[5].ItemId': ['Unknown item.'] } }),
      form,
    );

    expect(message).toBe('Unknown item.');
  });

  it('returns the errors under the empty key as general messages', () => {
    const message = service.applyErrors(
      httpError(400, { errors: { '': ['The accounts must differ.'] } }),
      form,
    );

    expect(message).toBe('The accounts must differ.');
  });

  it('returns errors of unknown fields as general messages, joined by a space', () => {
    const message = service.applyErrors(
      httpError(400, { errors: { '': ['First.'], Unknown: ['Second.'] } }),
      form,
    );

    expect(message).toBe('First. Second.');
  });

  it.each([
    ['a body without errors', 400, {}],
    ['an empty body', 500, null],
    ['a network failure', 0, new ProgressEvent('error')],
  ])('returns the generic message for %s', (_, status, body) => {
    expect(service.applyErrors(httpError(status, body), form)).toBe(
      'An unexpected error occurred. Please try again.',
    );
  });
});
