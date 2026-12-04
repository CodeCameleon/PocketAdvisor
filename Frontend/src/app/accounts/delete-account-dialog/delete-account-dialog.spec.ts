import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { DeleteAccountDialog } from './delete-account-dialog';
import { AccountService } from '../../core/services/account';
import { createDialogRefMock, httpError } from '../../../testing/test-helpers';

describe('DeleteAccountDialog', () => {
  let component: DeleteAccountDialog;
  let element: HTMLElement;
  let dialogRef: ReturnType<typeof createDialogRefMock>;
  const accountService = { deleteAccount: vi.fn() };

  beforeEach(() => {
    dialogRef = createDialogRefMock();
    accountService.deleteAccount.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [DeleteAccountDialog],
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: MAT_DIALOG_DATA, useValue: { id: 'a1', name: 'Wallet' } },
        { provide: AccountService, useValue: accountService },
      ],
    });
    const fixture = TestBed.createComponent(DeleteAccountDialog);
    fixture.detectChanges();
    component = fixture.componentInstance;
    element = fixture.nativeElement;
  });

  it('names the account that will be deleted', () => {
    expect(element.textContent).toContain('Wallet');
  });

  it('deletes the account and closes with true', () => {
    component.onConfirm();

    expect(accountService.deleteAccount).toHaveBeenCalledWith('a1');
    expect(dialogRef.close).toHaveBeenCalledWith(true);
    expect(component.loading()).toBe(false);
  });

  it('stays open with a not-found message on 404', () => {
    accountService.deleteAccount.mockReturnValue(throwError(() => httpError(404)));

    component.onConfirm();

    expect(component.errorMessage()).toBe('Account not found. It may have already been deleted.');
    expect(component.loading()).toBe(false);
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('stays open with a retry message on other errors', () => {
    accountService.deleteAccount.mockReturnValue(throwError(() => httpError(500)));

    component.onConfirm();

    expect(component.errorMessage()).toBe('Failed to delete the account. Please try again.');
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('closes with false on cancel without deleting', () => {
    component.onCancel();

    expect(dialogRef.close).toHaveBeenCalledWith(false);
    expect(accountService.deleteAccount).not.toHaveBeenCalled();
  });
});
