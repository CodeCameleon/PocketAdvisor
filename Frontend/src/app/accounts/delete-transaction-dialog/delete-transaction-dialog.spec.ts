import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { DeleteTransactionDialog } from './delete-transaction-dialog';
import { TransactionService } from '../../core/services/transaction';
import { createDialogRefMock, httpError } from '../../../testing/test-helpers';

describe('DeleteTransactionDialog', () => {
  let dialogRef: ReturnType<typeof createDialogRefMock>;
  const transactionService = { deleteTransaction: vi.fn() };

  function render(itemCount: number) {
    TestBed.configureTestingModule({
      imports: [DeleteTransactionDialog],
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        {
          provide: MAT_DIALOG_DATA,
          useValue: { id: 't1', occurredAt: '2026-12-01T10:00:00Z', itemCount },
        },
        { provide: TransactionService, useValue: transactionService },
      ],
    });
    const fixture = TestBed.createComponent(DeleteTransactionDialog);
    fixture.detectChanges();
    return { component: fixture.componentInstance, text: fixture.nativeElement.textContent };
  }

  beforeEach(() => {
    dialogRef = createDialogRefMock();
    transactionService.deleteTransaction.mockReset().mockReturnValue(of(undefined));
  });

  it('shows the date and the number of items that will be deleted', () => {
    const { text } = render(3);

    expect(text).toContain('Dec 1, 2026');
    expect(text).toContain('its 3 items');
  });

  it('uses the singular for a single item', () => {
    expect(render(1).text).toContain('its item');
  });

  it('deletes the transaction and closes with true', () => {
    const { component } = render(2);

    component.onConfirm();

    expect(transactionService.deleteTransaction).toHaveBeenCalledWith('t1');
    expect(dialogRef.close).toHaveBeenCalledWith(true);
  });

  it.each([
    [404, 'Transaction not found. It may have already been deleted.'],
    [500, 'Failed to delete the transaction. Please try again.'],
  ])('stays open with the right message on %i', (status, message) => {
    transactionService.deleteTransaction.mockReturnValue(throwError(() => httpError(status)));
    const { component } = render(2);

    component.onConfirm();

    expect(component.errorMessage()).toBe(message);
    expect(component.loading()).toBe(false);
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('closes with false on cancel without deleting', () => {
    const { component } = render(2);

    component.onCancel();

    expect(dialogRef.close).toHaveBeenCalledWith(false);
    expect(transactionService.deleteTransaction).not.toHaveBeenCalled();
  });
});
