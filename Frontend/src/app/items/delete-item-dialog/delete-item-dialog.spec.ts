import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { DeleteItemDialog } from './delete-item-dialog';
import { ItemService } from '../../core/services/item';
import { createDialogRefMock, httpError } from '../../../testing/test-helpers';

describe('DeleteItemDialog', () => {
  let component: DeleteItemDialog;
  let element: HTMLElement;
  let dialogRef: ReturnType<typeof createDialogRefMock>;
  const service = { deleteItem: vi.fn() };

  beforeEach(() => {
    dialogRef = createDialogRefMock();
    service.deleteItem.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [DeleteItemDialog],
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: MAT_DIALOG_DATA, useValue: { id: 'x1', name: 'Groceries' } },
        { provide: ItemService, useValue: service },
      ],
    });
    const fixture = TestBed.createComponent(DeleteItemDialog);
    fixture.detectChanges();
    component = fixture.componentInstance;
    element = fixture.nativeElement;
  });

  it('names the item that will be deleted', () => {
    expect(element.textContent).toContain('Groceries');
  });

  it('deletes the item and closes with true', () => {
    component.onConfirm();

    expect(service.deleteItem).toHaveBeenCalledWith('x1');
    expect(dialogRef.close).toHaveBeenCalledWith(true);
    expect(component.loading()).toBe(false);
  });

  it('stays open with a not-found message on 404', () => {
    service.deleteItem.mockReturnValue(throwError(() => httpError(404)));

    component.onConfirm();

    expect(component.errorMessage()).toBe('Item not found. It may have already been deleted.');
    expect(component.loading()).toBe(false);
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('stays open with a retry message on other errors', () => {
    service.deleteItem.mockReturnValue(throwError(() => httpError(500)));

    component.onConfirm();

    expect(component.errorMessage()).toBe('Failed to delete the item. Please try again.');
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('closes with false on cancel without deleting', () => {
    component.onCancel();

    expect(dialogRef.close).toHaveBeenCalledWith(false);
    expect(service.deleteItem).not.toHaveBeenCalled();
  });
});
