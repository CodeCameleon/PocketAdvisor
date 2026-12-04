import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { AccountList } from './account-list';
import { AccountService } from '../../core/services/account';
import { CurrencyCode } from '../../core/enums/currency-code';
import { CreateAccountDialog } from '../create-account-dialog/create-account-dialog';
import { UpdateAccountNameDialog } from '../update-account-name-dialog/update-account-name-dialog';
import { DeleteAccountDialog } from '../delete-account-dialog/delete-account-dialog';

describe('AccountList', () => {
  const accounts = [
    { id: 'a1', name: 'Wallet', calculatedBalance: 1500, currencyCode: CurrencyCode.Huf },
    { id: 'a2', name: 'Savings', calculatedBalance: 20, currencyCode: CurrencyCode.Eur },
  ];

  let component: AccountList;
  let element: HTMLElement;
  const service = { getAccounts: vi.fn() };
  const dialog = { open: vi.fn() };

  function render(): void {
    const fixture = TestBed.createComponent(AccountList);
    fixture.detectChanges();
    component = fixture.componentInstance;
    element = fixture.nativeElement;
  }

  /** Makes the next dialog close with the given result. */
  function closeDialogWith(result: boolean): void {
    dialog.open.mockReturnValue({ afterClosed: () => of(result) });
  }

  beforeEach(() => {
    service.getAccounts.mockReset().mockReturnValue(of(accounts));
    dialog.open.mockReset();

    TestBed.configureTestingModule({
      imports: [AccountList],
      providers: [
        provideRouter([]),
        { provide: AccountService, useValue: service },
        { provide: MatDialog, useValue: dialog },
      ],
    });
  });

  it('loads and shows the accounts', () => {
    render();

    expect(service.getAccounts).toHaveBeenCalledTimes(1);
    expect(component.loading()).toBe(false);
    expect(component.accounts()).toEqual(accounts);
    for (const account of [
      { id: 'a1', name: 'Wallet', calculatedBalance: 1500, currencyCode: CurrencyCode.Huf },
      { id: 'a2', name: 'Savings', calculatedBalance: 20, currencyCode: CurrencyCode.Eur },
    ]) {
      expect(element.textContent).toContain(account.name);
    }
  });

  it('shows an error message when the accounts cannot be loaded', () => {
    service.getAccounts.mockReturnValue(throwError(() => new Error('offline')));

    render();

    expect(component.errorMessage()).toBe('Failed to load accounts. Please try again.');
    expect(component.loading()).toBe(false);
  });

  it('openCreateDialog opens CreateAccountDialog and reloads the list when it closes with true', () => {
    render();
    closeDialogWith(true);

    component.openCreateDialog();

    expect(dialog.open).toHaveBeenCalledWith(CreateAccountDialog, expect.any(Object));
    expect(service.getAccounts).toHaveBeenCalledTimes(2);
  });

  it('openCreateDialog does not reload the list when the dialog is cancelled', () => {
    render();
    closeDialogWith(false);

    component.openCreateDialog();

    expect(service.getAccounts).toHaveBeenCalledTimes(1);
  });

  it('openRenameDialog opens UpdateAccountNameDialog and reloads the list when it closes with true', () => {
    render();
    closeDialogWith(true);

    component.openRenameDialog(accounts[0]);

    expect(dialog.open).toHaveBeenCalledWith(UpdateAccountNameDialog, expect.any(Object));
    expect(dialog.open.mock.calls[0][1].data).toEqual({
      id: accounts[0].id,
      name: accounts[0].name,
    });
    expect(service.getAccounts).toHaveBeenCalledTimes(2);
  });

  it('openRenameDialog does not reload the list when the dialog is cancelled', () => {
    render();
    closeDialogWith(false);

    component.openRenameDialog(accounts[0]);

    expect(service.getAccounts).toHaveBeenCalledTimes(1);
  });

  it('openDeleteDialog opens DeleteAccountDialog and reloads the list when it closes with true', () => {
    render();
    closeDialogWith(true);

    component.openDeleteDialog(accounts[0]);

    expect(dialog.open).toHaveBeenCalledWith(DeleteAccountDialog, expect.any(Object));
    expect(dialog.open.mock.calls[0][1].data).toEqual({
      id: accounts[0].id,
      name: accounts[0].name,
    });
    expect(service.getAccounts).toHaveBeenCalledTimes(2);
  });

  it('openDeleteDialog does not reload the list when the dialog is cancelled', () => {
    render();
    closeDialogWith(false);

    component.openDeleteDialog(accounts[0]);

    expect(service.getAccounts).toHaveBeenCalledTimes(1);
  });

  it('openTransactions navigates to the page of the account', () => {
    render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    component.openTransactions(accounts[0]);

    expect(navigate).toHaveBeenCalledWith(['/accounts', 'a1', 'transactions']);
  });

  it('turns the numeric currency code into the ISO 4217 letter code', () => {
    render();

    expect(component.currencyAlpha(CurrencyCode.Huf)).toBe('HUF');
    expect(component.currencyAlpha(CurrencyCode.Usd)).toBe('USD');
  });
});
