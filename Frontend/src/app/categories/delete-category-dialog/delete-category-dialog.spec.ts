import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { DeleteCategoryDialog } from './delete-category-dialog';
import { CategoryService } from '../../core/services/category';
import { createDialogRefMock, httpError } from '../../../testing/test-helpers';

describe('DeleteCategoryDialog', () => {
  let component: DeleteCategoryDialog;
  let element: HTMLElement;
  let dialogRef: ReturnType<typeof createDialogRefMock>;
  const service = { deletePersonalCategory: vi.fn() };

  beforeEach(() => {
    dialogRef = createDialogRefMock();
    service.deletePersonalCategory.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [DeleteCategoryDialog],
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: MAT_DIALOG_DATA, useValue: { id: 'x1', name: 'Groceries' } },
        { provide: CategoryService, useValue: service },
      ],
    });
    const fixture = TestBed.createComponent(DeleteCategoryDialog);
    fixture.detectChanges();
    component = fixture.componentInstance;
    element = fixture.nativeElement;
  });

  it('names the category that will be deleted', () => {
    expect(element.textContent).toContain('Groceries');
  });

  it('deletes the category and closes with true', () => {
    component.onConfirm();

    expect(service.deletePersonalCategory).toHaveBeenCalledWith('x1');
    expect(dialogRef.close).toHaveBeenCalledWith(true);
    expect(component.loading()).toBe(false);
  });

  it('stays open with a not-found message on 404', () => {
    service.deletePersonalCategory.mockReturnValue(throwError(() => httpError(404)));

    component.onConfirm();

    expect(component.errorMessage()).toBe('Category not found. It may have already been deleted.');
    expect(component.loading()).toBe(false);
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('stays open with a retry message on other errors', () => {
    service.deletePersonalCategory.mockReturnValue(throwError(() => httpError(500)));

    component.onConfirm();

    expect(component.errorMessage()).toBe('Failed to delete the category. Please try again.');
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('closes with false on cancel without deleting', () => {
    component.onCancel();

    expect(dialogRef.close).toHaveBeenCalledWith(false);
    expect(service.deletePersonalCategory).not.toHaveBeenCalled();
  });
});
