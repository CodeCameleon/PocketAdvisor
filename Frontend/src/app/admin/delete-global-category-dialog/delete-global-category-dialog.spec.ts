import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { DeleteGlobalCategoryDialog } from './delete-global-category-dialog';
import { CategoryService } from '../../core/services/category';
import { createDialogRefMock, httpError } from '../../../testing/test-helpers';

describe('DeleteGlobalCategoryDialog', () => {
  let component: DeleteGlobalCategoryDialog;
  let element: HTMLElement;
  let dialogRef: ReturnType<typeof createDialogRefMock>;
  const service = { deleteGlobalCategory: vi.fn() };

  beforeEach(() => {
    dialogRef = createDialogRefMock();
    service.deleteGlobalCategory.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [DeleteGlobalCategoryDialog],
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: MAT_DIALOG_DATA, useValue: { id: 'x1', name: 'Groceries' } },
        { provide: CategoryService, useValue: service },
      ],
    });
    const fixture = TestBed.createComponent(DeleteGlobalCategoryDialog);
    fixture.detectChanges();
    component = fixture.componentInstance;
    element = fixture.nativeElement;
  });

  it('names the category that will be deleted', () => {
    expect(element.textContent).toContain('Groceries');
  });

  it('deletes the category and closes with true', () => {
    component.onConfirm();

    expect(service.deleteGlobalCategory).toHaveBeenCalledWith('x1');
    expect(dialogRef.close).toHaveBeenCalledWith(true);
    expect(component.loading()).toBe(false);
  });

  it('stays open with a not-found message on 404', () => {
    service.deleteGlobalCategory.mockReturnValue(throwError(() => httpError(404)));

    component.onConfirm();

    expect(component.errorMessage()).toBe('Category not found. It may have already been deleted.');
    expect(component.loading()).toBe(false);
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('stays open with a retry message on other errors', () => {
    service.deleteGlobalCategory.mockReturnValue(throwError(() => httpError(500)));

    component.onConfirm();

    expect(component.errorMessage()).toBe('Failed to delete the category. Please try again.');
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  // The backend refuses to delete a global category that is still in use, with a 400
  // and a general message. That message is shown instead of the generic one.
  it('shows the reason of the backend when it refuses the deletion with 400', () => {
    service.deleteGlobalCategory.mockReturnValue(
      throwError(() => httpError(400, { errors: { '': ['The category is still in use.'] } })),
    );

    component.onConfirm();

    expect(component.errorMessage()).toBe('The category is still in use.');
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('falls back to the retry message on a 400 without a general message', () => {
    service.deleteGlobalCategory.mockReturnValue(
      throwError(() => httpError(400, { errors: { Id: ['Invalid.'] } })),
    );

    component.onConfirm();

    expect(component.errorMessage()).toBe('Failed to delete the category. Please try again.');
  });

  it('closes with false on cancel without deleting', () => {
    component.onCancel();

    expect(dialogRef.close).toHaveBeenCalledWith(false);
    expect(service.deleteGlobalCategory).not.toHaveBeenCalled();
  });
});
