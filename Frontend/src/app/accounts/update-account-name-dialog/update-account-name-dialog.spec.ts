import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { UpdateAccountNameDialog } from './update-account-name-dialog';
import { AccountService } from '../../core/services/account';
import { createDialogRefMock, httpError } from '../../../testing/test-helpers';

describe('UpdateAccountNameDialog', () => {
  let component: UpdateAccountNameDialog;
  let dialogRef: ReturnType<typeof createDialogRefMock>;
  const service = { updateAccountName: vi.fn() };

  beforeEach(() => {
    dialogRef = createDialogRefMock();
    service.updateAccountName.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [UpdateAccountNameDialog],
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: MAT_DIALOG_DATA, useValue: { id: 'x1', name: 'Food' } },
        { provide: AccountService, useValue: service },
      ],
    });
    const fixture = TestBed.createComponent(UpdateAccountNameDialog);
    fixture.detectChanges();
    component = fixture.componentInstance;
  });

  it('starts with the current name of the account', () => {
    expect(component.form.controls.name.value).toBe('Food');
  });

  it('saves the new name and closes with true', () => {
    component.form.controls.name.setValue('Groceries');

    component.onSubmit();

    expect(service.updateAccountName).toHaveBeenCalledWith('x1', { name: 'Groceries' });
    expect(dialogRef.close).toHaveBeenCalledWith(true);
    expect(component.loading()).toBe(false);
  });

  it('shows a validation error of the backend on the name field and stays open', () => {
    service.updateAccountName.mockReturnValue(
      throwError(() => httpError(400, { errors: { Name: ['The name is too long.'] } })),
    );

    component.onSubmit();

    expect(component.form.controls.name.errors).toEqual({ serverError: 'The name is too long.' });
    expect(component.loading()).toBe(false);
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('shows a general message when the name is already taken', () => {
    service.updateAccountName.mockReturnValue(throwError(() => httpError(409)));

    component.onSubmit();

    expect(component.errorMessage()).toBe('A conflict occurred. This resource may already exist.');
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('closes with false on cancel without saving', () => {
    component.onCancel();

    expect(dialogRef.close).toHaveBeenCalledWith(false);
    expect(service.updateAccountName).not.toHaveBeenCalled();
  });
});
