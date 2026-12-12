import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { of, Subject, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { AccountTransactions } from './account-transactions';
import { AccountService } from '../../core/services/account';
import { ItemService } from '../../core/services/item';
import { TransactionService } from '../../core/services/transaction';
import { TransactionResponse } from '../../core/models/transaction-response';
import { CurrencyCode } from '../../core/enums/currency-code';
import { Unit } from '../../core/enums/unit';
import { UnitCategory } from '../../core/enums/unit-category';
import { CreateTransactionDialog } from '../create-transaction-dialog/create-transaction-dialog';
import { DeleteTransactionDialog } from '../delete-transaction-dialog/delete-transaction-dialog';
import { createClickEvent, httpError } from '../../../testing/test-helpers';

describe('AccountTransactions', () => {
  const accounts = [
    { id: 'a1', name: 'Wallet', calculatedBalance: 1000, currencyCode: CurrencyCode.Huf },
    { id: 'a2', name: 'Savings', calculatedBalance: 5000, currencyCode: CurrencyCode.Huf },
  ];
  const items = [
    { id: 'bread', name: 'Bread', unitCategory: UnitCategory.Uncategorized },
    { id: 'milk', name: 'Milk', unitCategory: UnitCategory.Volume },
  ];

  function tx(
    id: string,
    occurredAt: string,
    from: string | null,
    to: string | null,
    prices: number[],
    exchangeRate: number | null = null,
  ): TransactionResponse {
    return {
      id,
      occurredAt,
      categoryId: 'c1',
      fromAccountId: from,
      toAccountId: to,
      exchangeRate,
      items: prices.map((totalPrice, i) => ({
        itemId: i === 0 ? 'bread' : 'milk',
        totalPrice,
        amountValue: 1,
        amountUnit: Unit.Piece,
      })),
    };
  }

  const older = tx('t-old', '2026-11-01T10:00:00Z', 'a1', null, [300, 450]);
  const newer = tx('t-new', '2026-12-01T10:00:00Z', null, 'a1', [10000]);

  let component: AccountTransactions;
  const accountService = { getAccounts: vi.fn() };
  const itemService = { getItems: vi.fn() };
  const transactionService = { getTransactions: vi.fn(), deleteTransactionItem: vi.fn() };
  const dialog = { open: vi.fn() };

  function render(): void {
    const fixture = TestBed.createComponent(AccountTransactions);
    fixture.detectChanges();
    component = fixture.componentInstance;
  }

  function closeDialogWith(result: boolean): void {
    dialog.open.mockReturnValue({ afterClosed: () => of(result) });
  }

  beforeEach(() => {
    accountService.getAccounts.mockReset().mockReturnValue(of(accounts));
    itemService.getItems.mockReset().mockReturnValue(of(items));
    transactionService.getTransactions.mockReset().mockReturnValue(of([older, newer]));
    transactionService.deleteTransactionItem.mockReset().mockReturnValue(of(undefined));
    dialog.open.mockReset();

    TestBed.configureTestingModule({
      imports: [AccountTransactions],
      providers: [
        provideRouter([]),
        provideNoopAnimations(),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ id: 'a1' }) } },
        },
        { provide: AccountService, useValue: accountService },
        { provide: ItemService, useValue: itemService },
        { provide: TransactionService, useValue: transactionService },
        { provide: MatDialog, useValue: dialog },
      ],
    });
  });

  describe('loading', () => {
    it('loads the account of the route and its transactions, newest first', () => {
      render();

      expect(transactionService.getTransactions).toHaveBeenCalledWith('a1');
      expect(component.account()).toEqual(accounts[0]);
      expect(component.transactions().map((t) => t.id)).toEqual(['t-new', 't-old']);
      expect(component.loading()).toBe(false);
    });

    it('reports when the account details cannot be loaded', () => {
      itemService.getItems.mockReturnValue(throwError(() => httpError(500)));

      render();

      expect(component.errorMessage()).toBe('Failed to load account details. Please try again.');
      expect(transactionService.getTransactions).not.toHaveBeenCalled();
      expect(component.loading()).toBe(false);
    });

    it('reports when the transactions cannot be loaded', () => {
      transactionService.getTransactions.mockReturnValue(throwError(() => httpError(500)));

      render();

      expect(component.errorMessage()).toBe('Failed to load transactions. Please try again.');
      expect(component.loading()).toBe(false);
    });
  });

  describe('display helpers', () => {
    beforeEach(() => render());

    it('shows money leaving the account as a negative sum of its items', () => {
      expect(component.transactionAmount(older)).toBe(-750);
    });

    it('shows money arriving at the account as a positive amount', () => {
      expect(component.transactionAmount(newer)).toBe(10000);
    });

    it('shows a transfer from this account to another one as negative', () => {
      expect(component.transactionAmount(tx('t', '2026-12-02', 'a1', 'a2', [200]))).toBe(-200);
    });

    it('converts a transfer arriving from another currency with its rate, rounded per item', () => {
      // 1 HUF = 0.003125 USD: 1000 HUF is 3.125 USD and 1 HUF is 0.003125 USD, rounded to 3.13 and 0.
      const incoming = tx('t', '2026-12-02', 'a2', 'a1', [1000, 1], 0.003125);

      expect(component.itemPrice(incoming, 1000)).toBe(3.13);
      expect(component.itemPrice(incoming, 1)).toBe(0);
      expect(component.transactionAmount(incoming)).toBe(3.13);
    });

    it('keeps the source currency prices of a converted transfer leaving this account', () => {
      const outgoing = tx('t', '2026-12-02', 'a1', 'a2', [1000], 0.0025);

      expect(component.itemPrice(outgoing, 1000)).toBe(1000);
      expect(component.transactionAmount(outgoing)).toBe(-1000);
    });

    it('names the items, with a fallback for an unknown item', () => {
      expect(component.itemName('milk')).toBe('Milk');
      expect(component.itemName('gone')).toBe('Unknown item');
    });

    it('labels the units, with the number as a fallback', () => {
      expect(component.unitLabel(Unit.KilowattHour)).toBe('Kilowatt-hour');
      expect(component.unitLabel(9999 as Unit)).toBe('9999');
    });

    it('turns the numeric currency code into the ISO 4217 letter code', () => {
      expect(component.currencyAlpha(CurrencyCode.Eur)).toBe('EUR');
    });

    it('expands one transaction at a time and collapses it on a second click', () => {
      component.toggleExpand('t-new');
      expect(component.expandedTxId()).toBe('t-new');

      component.toggleExpand('t-old');
      expect(component.expandedTxId()).toBe('t-old');

      component.toggleExpand('t-old');
      expect(component.expandedTxId()).toBeNull();
    });
  });

  describe('deleteItem', () => {
    beforeEach(() => render());

    it('removes the item from the transaction and reloads the balance', () => {
      const event = createClickEvent();
      accountService.getAccounts.mockReturnValue(
        of([{ ...accounts[0], calculatedBalance: 1450 }, accounts[1]]),
      );

      component.deleteItem(older, 'milk', event);

      expect(event.stopPropagation).toHaveBeenCalled();
      expect(transactionService.deleteTransactionItem).toHaveBeenCalledWith('t-old', 'milk');
      const updated = component.transactions().find((t) => t.id === 't-old')!;
      expect(updated.items.map((i) => i.itemId)).toEqual(['bread']);
      expect(component.account()?.calculatedBalance).toBe(1450);
      expect(component.deletingItemId()).toBeNull();
    });

    it('does not delete the last item of a transaction', () => {
      component.deleteItem(newer, 'bread', createClickEvent());

      expect(transactionService.deleteTransactionItem).not.toHaveBeenCalled();
    });

    it('ignores a second deletion while one is still running', () => {
      transactionService.deleteTransactionItem.mockReturnValue(new Subject<void>());

      component.deleteItem(older, 'milk', createClickEvent());
      component.deleteItem(older, 'bread', createClickEvent());

      expect(transactionService.deleteTransactionItem).toHaveBeenCalledTimes(1);
      expect(component.deletingItemId()).toBe('milk');
    });

    it('keeps the item when the deletion fails', () => {
      transactionService.deleteTransactionItem.mockReturnValue(throwError(() => httpError(500)));

      component.deleteItem(older, 'milk', createClickEvent());

      expect(component.transactions().find((t) => t.id === 't-old')!.items).toHaveLength(2);
      expect(component.deletingItemId()).toBeNull();
    });
  });

  describe('dialogs', () => {
    beforeEach(() => render());

    it('removes a deleted transaction from the list and reloads the balance', () => {
      closeDialogWith(true);
      const event = createClickEvent();

      component.openDeleteDialog(older, event);

      expect(event.stopPropagation).toHaveBeenCalled();
      expect(dialog.open).toHaveBeenCalledWith(DeleteTransactionDialog, expect.any(Object));
      expect(dialog.open.mock.calls[0][1].data).toEqual({
        id: 't-old',
        occurredAt: older.occurredAt,
        itemCount: 2,
      });
      expect(component.transactions().map((t) => t.id)).toEqual(['t-new']);
      expect(accountService.getAccounts).toHaveBeenCalledTimes(2);
    });

    it('keeps the transaction when the delete dialog is cancelled', () => {
      closeDialogWith(false);

      component.openDeleteDialog(older, createClickEvent());

      expect(component.transactions()).toHaveLength(2);
      expect(accountService.getAccounts).toHaveBeenCalledTimes(1);
    });

    it('opens the create dialog for this account with the other accounts as transfer targets', () => {
      closeDialogWith(false);

      component.openCreateDialog();

      expect(dialog.open).toHaveBeenCalledWith(CreateTransactionDialog, expect.any(Object));
      expect(dialog.open.mock.calls[0][1].data).toEqual({
        accountId: 'a1',
        currencyCode: CurrencyCode.Huf,
        otherAccounts: [accounts[1]],
      });
      expect(transactionService.getTransactions).toHaveBeenCalledTimes(1);
    });

    it('reloads everything after a transaction was created', () => {
      closeDialogWith(true);

      component.openCreateDialog();

      expect(transactionService.getTransactions).toHaveBeenCalledTimes(2);
    });
  });

  it('goes back to the account list', () => {
    render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    component.goBack();

    expect(navigate).toHaveBeenCalledWith(['/accounts']);
  });
});
