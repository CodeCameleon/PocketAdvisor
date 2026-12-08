import { TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { CreateAccountDialog } from './create-account-dialog';
import { AccountService } from '../../core/services/account';
import { CurrencyCode } from '../../core/enums/currency-code';
import { createDialogRefMock, httpError } from '../../../testing/test-helpers';

describe('CreateAccountDialog', () => {
  let component: CreateAccountDialog;
  let dialogRef: ReturnType<typeof createDialogRefMock>;
  const accountService = { createAccount: vi.fn() };

  beforeEach(() => {
    dialogRef = createDialogRefMock();
    accountService.createAccount.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [CreateAccountDialog],
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: AccountService, useValue: accountService },
      ],
    });
    const fixture = TestBed.createComponent(CreateAccountDialog);
    fixture.detectChanges();
    component = fixture.componentInstance;
  });

  it('starts with an empty name, a zero balance and the forint', () => {
    expect(component.form.getRawValue()).toEqual({
      name: '',
      balance: 0,
      currencyCode: CurrencyCode.Huf,
    });
  });

  it('offers every currency once, sorted by its label', () => {
    const values = component.allOptions.map((o) => o.value);
    const labels = component.allOptions.map((o) => o.label);
    const currencies = Object.values(CurrencyCode).filter((v) => typeof v === 'number');

    expect(new Set(values).size).toBe(currencies.length);
    expect(labels).toEqual([...labels].sort((a, b) => a.localeCompare(b)));
  });

  it('labels a currency with its ISO code and English name', () => {
    const huf = component.allOptions.find((o) => o.value === CurrencyCode.Huf);

    expect(huf?.label).toBe('HUF – Hungarian Forint');
  });

  it('pins the commonly used currencies to the top', () => {
    expect(component.pinnedOptions.map((o) => o.label.slice(0, 3))).toEqual([
      'AUD',
      'CAD',
      'EUR',
      'GBP',
      'HUF',
      'USD',
    ]);
  });

  it('creates the account and closes with true', () => {
    component.form.setValue({ name: 'Wallet', balance: 2500, currencyCode: CurrencyCode.Eur });

    component.onSubmit();

    expect(accountService.createAccount).toHaveBeenCalledWith({
      name: 'Wallet',
      balance: 2500,
      currencyCode: CurrencyCode.Eur,
    });
    expect(dialogRef.close).toHaveBeenCalledWith(true);
  });

  it('shows a validation error of the backend on the matching field and stays open', () => {
    accountService.createAccount.mockReturnValue(
      throwError(() => httpError(400, { errors: { CurrencyCode: ['Unsupported currency.'] } })),
    );

    component.onSubmit();

    expect(component.form.controls.currencyCode.errors).toEqual({
      serverError: 'Unsupported currency.',
    });
    expect(component.loading()).toBe(false);
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('closes with false on cancel without creating', () => {
    component.onCancel();

    expect(dialogRef.close).toHaveBeenCalledWith(false);
    expect(accountService.createAccount).not.toHaveBeenCalled();
  });
});
