import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { CreateTransactionDialog } from './create-transaction-dialog';
import { TransactionService } from '../../core/services/transaction';
import { CategoryService } from '../../core/services/category';
import { ItemService } from '../../core/services/item';
import { ExchangeRateService } from '../../core/services/exchange-rate';
import { CurrencyCode } from '../../core/enums/currency-code';
import { Unit } from '../../core/enums/unit';
import { UnitCategory } from '../../core/enums/unit-category';
import { createDialogRefMock, httpError } from '../../../testing/test-helpers';

describe('CreateTransactionDialog', () => {
  const categories = [{ id: 'c1', name: 'Food', isGlobal: true }];
  const items = [
    { id: 'flour', name: 'Flour', unitCategory: UnitCategory.Mass },
    { id: 'pen', name: 'Pen', unitCategory: UnitCategory.Uncategorized },
  ];
  const otherAccount = {
    id: 'a2',
    name: 'Savings',
    calculatedBalance: 0,
    currencyCode: CurrencyCode.Huf,
  };
  const euroAccount = {
    id: 'a3',
    name: 'Euro savings',
    calculatedBalance: 0,
    currencyCode: CurrencyCode.Eur,
  };
  const suggestion = { rate: 0.0025, date: '2026-03-05' };

  let component: CreateTransactionDialog;
  let fixture: ComponentFixture<CreateTransactionDialog>;
  let dialogRef: ReturnType<typeof createDialogRefMock>;
  const transactionService = { createTransaction: vi.fn() };
  const categoryService = { getCategories: vi.fn() };
  const itemService = { getItems: vi.fn() };
  const exchangeRateService = { getExchangeRate: vi.fn() };

  function render(): void {
    TestBed.configureTestingModule({
      imports: [CreateTransactionDialog],
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        {
          provide: MAT_DIALOG_DATA,
          useValue: {
            accountId: 'a1',
            currencyCode: CurrencyCode.Huf,
            otherAccounts: [otherAccount, euroAccount],
          },
        },
        { provide: TransactionService, useValue: transactionService },
        { provide: CategoryService, useValue: categoryService },
        { provide: ItemService, useValue: itemService },
        { provide: ExchangeRateService, useValue: exchangeRateService },
      ],
    });
    fixture = TestBed.createComponent(CreateTransactionDialog);
    fixture.detectChanges();
    component = fixture.componentInstance;
  }

  function row(index: number) {
    return component.itemsArray.at(index);
  }

  beforeEach(() => {
    // Only Date is faked, so the default date is known and the observables still run.
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2026, 2, 5, 23, 30));

    dialogRef = createDialogRefMock();
    transactionService.createTransaction.mockReset().mockReturnValue(of(undefined));
    categoryService.getCategories.mockReset().mockReturnValue(of(categories));
    itemService.getItems.mockReset().mockReturnValue(of(items));
    exchangeRateService.getExchangeRate.mockReset().mockReturnValue(of(suggestion));
  });

  afterEach(() => vi.useRealTimers());

  describe('loading', () => {
    it('loads the categories and the items', () => {
      render();

      expect(component.categories()).toEqual(categories);
      expect(component.items()).toEqual(items);
      expect(component.loadingData()).toBe(false);
      expect(component.errorMessage()).toBe('');
    });

    it('reports when the categories cannot be loaded', () => {
      categoryService.getCategories.mockReturnValue(throwError(() => httpError(500)));

      render();

      expect(component.errorMessage()).toBe('Failed to load categories.');
      expect(component.loadingData()).toBe(false);
      expect(itemService.getItems).not.toHaveBeenCalled();
    });

    it('reports when the items cannot be loaded', () => {
      itemService.getItems.mockReturnValue(throwError(() => httpError(500)));

      render();

      expect(component.errorMessage()).toBe('Failed to load items.');
      expect(component.loadingData()).toBe(false);
    });
  });

  describe('form', () => {
    beforeEach(() => render());

    it('starts as an expense of today, in local time, with one empty row', () => {
      expect(component.form.controls.occurredAt.value).toBe('2026-03-05');
      expect(component.form.controls.type.value).toEqual({ kind: 'expense' });
      // mat-select compares by reference, so the default must be the expense option itself.
      expect(component.form.controls.type.value).toBe(component.expense);
      expect(component.itemsArray.length).toBe(1);
      expect(row(0).getRawValue()).toEqual({
        itemId: '',
        totalPrice: 0,
        amount: 1,
        unit: Unit.Piece,
      });
    });

    it('shows the default type as selected in the type select', async () => {
      // mat-select picks the option that matches its value once the options exist.
      await fixture.whenStable();
      fixture.detectChanges();
      const typeSelect = (fixture.nativeElement as HTMLElement).querySelectorAll('mat-select')[1];

      expect(typeSelect.textContent).toContain('Expense (money out)');
    });

    it('offers a transfer to each of the other accounts', () => {
      expect(component.transferOptions).toEqual([
        { account: otherAccount, type: { kind: 'transfer', toAccountId: 'a2' } },
        { account: euroAccount, type: { kind: 'transfer', toAccountId: 'a3' } },
      ]);
    });

    it('adds rows and removes them, but always keeps one', () => {
      component.addItem();
      component.addItem();
      expect(component.itemsArray.length).toBe(3);

      component.removeItem(1);
      component.removeItem(0);
      component.removeItem(0);

      expect(component.itemsArray.length).toBe(1);
    });
  });

  describe('units', () => {
    beforeEach(() => render());

    it('offers every unit while no item is selected', () => {
      const all = Object.values(Unit).filter((v) => typeof v === 'number');

      expect(component.unitOptionsForRow(0)).toHaveLength(all.length);
    });

    it('offers only the units of the category of the selected item, sorted by name', () => {
      row(0).get('itemId')!.setValue('flour');

      expect(component.unitOptionsForRow(0).map((o) => o.label)).toEqual([
        'Gram',
        'Kilogram',
        'Milligram',
        'Tonne',
      ]);
    });

    it('offers only Piece for an uncategorized item', () => {
      row(0).get('itemId')!.setValue('pen');

      expect(component.unitOptionsForRow(0).map((o) => o.value)).toEqual([Unit.Piece]);
    });

    it('offers every unit when the selected item is not among the loaded items', () => {
      row(0).get('itemId')!.setValue('deleted-item');

      expect(component.unitOptionsForRow(0).length).toBeGreaterThan(1);
    });

    it('switches the unit to a valid one when the item changes', () => {
      row(0).get('itemId')!.setValue('flour');

      component.onItemChange(0);

      expect(row(0).get('unit')!.value).toBe(Unit.Gram);
    });

    it('gives every unit category at least one unit', () => {
      const categories = Object.values(UnitCategory).filter(
        (v): v is UnitCategory => typeof v === 'number',
      );

      for (const unitCategory of categories) {
        component.items.set([{ id: 'x', name: 'X', unitCategory }]);
        row(0).get('itemId')!.setValue('x');

        expect(component.unitOptionsForRow(0).length, UnitCategory[unitCategory]).toBeGreaterThan(
          0,
        );
      }
    });
  });

  describe('exchange rate', () => {
    beforeEach(() => render());

    function transferTo(index: number): void {
      component.form.controls.type.setValue(component.transferOptions[index].type);
    }

    it('asks for no rate while the transaction does not change currency', () => {
      transferTo(0);
      component.form.controls.type.setValue(component.income);

      expect(component.currencyPair()).toBeNull();
      expect(exchangeRateService.getExchangeRate).not.toHaveBeenCalled();
    });

    it('suggests the rate of the date for a transfer to another currency', () => {
      transferTo(1);

      expect(component.currencyPair()).toEqual({ from: CurrencyCode.Huf, to: CurrencyCode.Eur });
      expect(exchangeRateService.getExchangeRate).toHaveBeenCalledWith(
        CurrencyCode.Huf,
        CurrencyCode.Eur,
        '2026-03-05',
      );
      expect(component.suggestedRate()).toEqual(suggestion);
      expect(component.form.controls.exchangeRate.value).toBe(0.0025);
      expect(component.loadingRate()).toBe(false);
    });

    it('asks again for the new date', () => {
      transferTo(1);
      exchangeRateService.getExchangeRate.mockReturnValue(of({ rate: 0.0026, date: '2026-02-27' }));

      component.form.controls.occurredAt.setValue('2026-03-01');

      expect(exchangeRateService.getExchangeRate).toHaveBeenLastCalledWith(
        CurrencyCode.Huf,
        CurrencyCode.Eur,
        '2026-03-01',
      );
      expect(component.form.controls.exchangeRate.value).toBe(0.0026);
    });

    it('leaves the rate empty when no rate is stored for the date', () => {
      exchangeRateService.getExchangeRate.mockReturnValue(throwError(() => httpError(404)));

      transferTo(1);

      expect(component.suggestedRate()).toBeNull();
      expect(component.form.controls.exchangeRate.value).toBeNull();
      expect(component.loadingRate()).toBe(false);
    });

    it('shows the field with the suggestion as a hint', () => {
      transferTo(1);
      fixture.detectChanges();

      const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
      expect(text).toContain('Exchange rate (1 HUF in EUR)');
      expect(text).toContain('Suggested from the ECB rate of 2026-03-05: 0.0025');
    });

    it('clears the rate when the transfer is changed to an expense', () => {
      transferTo(1);

      component.form.controls.type.setValue(component.expense);

      expect(component.currencyPair()).toBeNull();
      expect(component.form.controls.exchangeRate.value).toBeNull();
    });
  });

  describe('submit', () => {
    beforeEach(() => {
      render();
      component.form.patchValue({ occurredAt: '2026-12-01', categoryId: 'c1' });
      row(0).setValue({ itemId: 'flour', totalPrice: 450, amount: 2, unit: Unit.Kilogram });
    });

    function sentRequest() {
      return transactionService.createTransaction.mock.calls[0][0];
    }

    it('sends an expense from the current account', () => {
      component.onSubmit();

      expect(sentRequest()).toEqual({
        occurredAt: '2026-12-01T00:00:00.000Z',
        categoryId: 'c1',
        fromAccountId: 'a1',
        toAccountId: null,
        exchangeRate: null,
        items: [{ itemId: 'flour', totalPrice: 450, amount: 2, unit: Unit.Kilogram }],
      });
      expect(dialogRef.close).toHaveBeenCalledWith(true);
    });

    it('sends an income to the current account', () => {
      component.form.controls.type.setValue(component.income);

      component.onSubmit();

      expect(sentRequest().fromAccountId).toBeNull();
      expect(sentRequest().toAccountId).toBe('a1');
    });

    it('sends a transfer from the current account to the selected account', () => {
      component.form.controls.type.setValue(component.transferOptions[0].type);

      component.onSubmit();

      expect(sentRequest().fromAccountId).toBe('a1');
      expect(sentRequest().toAccountId).toBe('a2');
    });

    it('sends the rate the user entered instead of the suggested one', () => {
      component.form.controls.type.setValue(component.transferOptions[1].type);
      component.form.controls.exchangeRate.setValue(0.00251);

      component.onSubmit();

      expect(sentRequest().toAccountId).toBe('a3');
      expect(sentRequest().exchangeRate).toBe(0.00251);
    });

    it('sends no rate for a transfer in the same currency', () => {
      component.form.controls.type.setValue(component.transferOptions[0].type);
      component.form.controls.exchangeRate.setValue(2);

      component.onSubmit();

      expect(sentRequest().exchangeRate).toBeNull();
    });

    it('sends null instead of an empty category and an empty item', () => {
      component.form.controls.categoryId.setValue('');
      row(0).get('itemId')!.setValue('');

      component.onSubmit();

      expect(sentRequest().categoryId).toBeNull();
      expect(sentRequest().items[0].itemId).toBeNull();
    });

    it('sends every row', () => {
      component.addItem();
      row(1).setValue({ itemId: 'pen', totalPrice: 300, amount: 3, unit: Unit.Piece });

      component.onSubmit();

      expect(sentRequest().items).toHaveLength(2);
      expect(sentRequest().items[1]).toEqual({
        itemId: 'pen',
        totalPrice: 300,
        amount: 3,
        unit: Unit.Piece,
      });
    });

    it('puts a backend error of a row on the field of that row and stays open', () => {
      component.addItem();
      transactionService.createTransaction.mockReturnValue(
        throwError(() =>
          httpError(400, { errors: { 'Items[1].TotalPrice': ['The price must be positive.'] } }),
        ),
      );

      component.onSubmit();

      expect(row(1).get('totalPrice')!.errors).toEqual({
        serverError: 'The price must be positive.',
      });
      expect(row(0).get('totalPrice')!.errors).toBeNull();
      expect(component.loading()).toBe(false);
      expect(dialogRef.close).not.toHaveBeenCalled();
    });
  });

  it('closes with false on cancel without saving', () => {
    render();

    component.onCancel();

    expect(dialogRef.close).toHaveBeenCalledWith(false);
    expect(transactionService.createTransaction).not.toHaveBeenCalled();
  });
});
