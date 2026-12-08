import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { UpdateGlobalCategoryNameDialog } from './update-global-category-name-dialog';
import { CategoryService } from '../../core/services/category';
import { createDialogRefMock, httpError } from '../../../testing/test-helpers';

describe('UpdateGlobalCategoryNameDialog', () => {
  let component: UpdateGlobalCategoryNameDialog;
  let dialogRef: ReturnType<typeof createDialogRefMock>;
  const service = { updateGlobalCategoryName: vi.fn() };

  beforeEach(() => {
    dialogRef = createDialogRefMock();
    service.updateGlobalCategoryName.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [UpdateGlobalCategoryNameDialog],
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: MAT_DIALOG_DATA, useValue: { id: 'x1', name: 'Food' } },
        { provide: CategoryService, useValue: service },
      ],
    });
    const fixture = TestBed.createComponent(UpdateGlobalCategoryNameDialog);
    fixture.detectChanges();
    component = fixture.componentInstance;
  });

  it('starts with the current name of the category', () => {
    expect(component.form.controls.name.value).toBe('Food');
  });

  it('saves the new name and closes with true', () => {
    component.form.controls.name.setValue('Groceries');

    component.onSubmit();

    expect(service.updateGlobalCategoryName).toHaveBeenCalledWith('x1', { name: 'Groceries' });
    expect(dialogRef.close).toHaveBeenCalledWith(true);
    expect(component.loading()).toBe(false);
  });

  it('shows a validation error of the backend on the name field and stays open', () => {
    service.updateGlobalCategoryName.mockReturnValue(
      throwError(() => httpError(400, { errors: { Name: ['The name is too long.'] } })),
    );

    component.onSubmit();

    expect(component.form.controls.name.errors).toEqual({ serverError: 'The name is too long.' });
    expect(component.loading()).toBe(false);
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('shows a general message when the name is already taken', () => {
    service.updateGlobalCategoryName.mockReturnValue(throwError(() => httpError(409)));

    component.onSubmit();

    expect(component.errorMessage()).toBe('A conflict occurred. This resource may already exist.');
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('closes with false on cancel without saving', () => {
    component.onCancel();

    expect(dialogRef.close).toHaveBeenCalledWith(false);
    expect(service.updateGlobalCategoryName).not.toHaveBeenCalled();
  });
});
