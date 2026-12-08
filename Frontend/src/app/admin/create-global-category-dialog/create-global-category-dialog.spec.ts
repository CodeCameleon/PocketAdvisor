import { TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { CreateGlobalCategoryDialog } from './create-global-category-dialog';
import { CategoryService } from '../../core/services/category';
import { createDialogRefMock, httpError } from '../../../testing/test-helpers';

describe('CreateGlobalCategoryDialog', () => {
  let component: CreateGlobalCategoryDialog;
  let dialogRef: ReturnType<typeof createDialogRefMock>;
  const service = { createGlobalCategory: vi.fn() };

  beforeEach(() => {
    dialogRef = createDialogRefMock();
    service.createGlobalCategory.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [CreateGlobalCategoryDialog],
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: CategoryService, useValue: service },
      ],
    });
    const fixture = TestBed.createComponent(CreateGlobalCategoryDialog);
    fixture.detectChanges();
    component = fixture.componentInstance;
  });

  it('creates the category and closes with true', () => {
    component.form.controls.name.setValue('Groceries');

    component.onSubmit();

    expect(service.createGlobalCategory).toHaveBeenCalledWith({ name: 'Groceries' });
    expect(dialogRef.close).toHaveBeenCalledWith(true);
    expect(component.loading()).toBe(false);
  });

  it('shows a validation error of the backend on the name field and stays open', () => {
    service.createGlobalCategory.mockReturnValue(
      throwError(() => httpError(400, { errors: { Name: ['The name is too long.'] } })),
    );

    component.onSubmit();

    expect(component.form.controls.name.errors).toEqual({ serverError: 'The name is too long.' });
    expect(component.loading()).toBe(false);
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('shows a general message when the name is already taken', () => {
    service.createGlobalCategory.mockReturnValue(throwError(() => httpError(409)));

    component.onSubmit();

    expect(component.errorMessage()).toBe('A conflict occurred. This resource may already exist.');
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('closes with false on cancel without saving', () => {
    component.onCancel();

    expect(dialogRef.close).toHaveBeenCalledWith(false);
    expect(service.createGlobalCategory).not.toHaveBeenCalled();
  });
});
