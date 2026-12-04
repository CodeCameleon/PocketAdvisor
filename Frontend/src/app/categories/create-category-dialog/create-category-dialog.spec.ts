import { TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { CreateCategoryDialog } from './create-category-dialog';
import { CategoryService } from '../../core/services/category';
import { createDialogRefMock, httpError } from '../../../testing/test-helpers';

describe('CreateCategoryDialog', () => {
  let component: CreateCategoryDialog;
  let dialogRef: ReturnType<typeof createDialogRefMock>;
  const service = { createPersonalCategory: vi.fn() };

  beforeEach(() => {
    dialogRef = createDialogRefMock();
    service.createPersonalCategory.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [CreateCategoryDialog],
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: CategoryService, useValue: service },
      ],
    });
    const fixture = TestBed.createComponent(CreateCategoryDialog);
    fixture.detectChanges();
    component = fixture.componentInstance;
  });

  it('creates the category and closes with true', () => {
    component.form.controls.name.setValue('Groceries');

    component.onSubmit();

    expect(service.createPersonalCategory).toHaveBeenCalledWith({ name: 'Groceries' });
    expect(dialogRef.close).toHaveBeenCalledWith(true);
    expect(component.loading()).toBe(false);
  });

  it('shows a validation error of the backend on the name field and stays open', () => {
    service.createPersonalCategory.mockReturnValue(
      throwError(() => httpError(400, { errors: { Name: ['The name is too long.'] } })),
    );

    component.onSubmit();

    expect(component.form.controls.name.errors).toEqual({ serverError: 'The name is too long.' });
    expect(component.loading()).toBe(false);
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('shows a general message when the name is already taken', () => {
    service.createPersonalCategory.mockReturnValue(throwError(() => httpError(409)));

    component.onSubmit();

    expect(component.errorMessage()).toBe('A conflict occurred. This resource may already exist.');
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('closes with false on cancel without saving', () => {
    component.onCancel();

    expect(dialogRef.close).toHaveBeenCalledWith(false);
    expect(service.createPersonalCategory).not.toHaveBeenCalled();
  });
});
