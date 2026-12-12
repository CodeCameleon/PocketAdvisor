import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { ItemDetail } from './item-detail';
import { AccountService } from '../../core/services/account';
import { ItemService } from '../../core/services/item';
import { TransactionService } from '../../core/services/transaction';
import { TransactionResponse } from '../../core/models/transaction-response';
import { CurrencyCode } from '../../core/enums/currency-code';
import { Unit } from '../../core/enums/unit';
import { UnitCategory } from '../../core/enums/unit-category';
import { httpError } from '../../../testing/test-helpers';

/** Chart.js is loaded from a CDN script at runtime, so the tests replace the global. */
class ChartMock {
  static instances: ChartMock[] = [];
  readonly destroy = vi.fn();
  constructor(
    readonly canvas: HTMLCanvasElement,
    readonly config: { data: { labels: string[]; datasets: { data: number[] }[] } },
  ) {
    ChartMock.instances.push(this);
  }
}

describe('ItemDetail', () => {
  const accounts = [
    { id: 'huf', name: 'Wallet', calculatedBalance: 0, currencyCode: CurrencyCode.Huf },
    { id: 'eur', name: 'Euro', calculatedBalance: 0, currencyCode: CurrencyCode.Eur },
  ];
  const items = [
    { id: 'milk', name: 'Milk', unitCategory: UnitCategory.Volume },
    { id: 'bread', name: 'Bread', unitCategory: UnitCategory.Uncategorized },
  ];

  function tx(id: string, occurredAt: string, accountId: string, lines: [string, number][]) {
    return {
      id,
      occurredAt,
      categoryId: 'c1',
      fromAccountId: accountId,
      toAccountId: null,
      exchangeRate: null,
      items: lines.map(([itemId, totalPrice]) => ({
        itemId,
        totalPrice,
        amountValue: 1,
        amountUnit: Unit.Liter,
      })),
    } as TransactionResponse;
  }

  const transactions = [
    tx('t3', '2026-12-03T18:00:00Z', 'huf', [['milk', 500]]),
    tx('t1', '2026-12-01T08:00:00Z', 'huf', [
      ['milk', 400],
      ['bread', 900],
    ]),
    tx('t2', '2026-12-01T19:00:00Z', 'huf', [['milk', 450]]),
  ];

  let fixture: ComponentFixture<ItemDetail>;
  let component: ItemDetail;
  const itemService = { getItems: vi.fn() };
  const accountService = { getAccounts: vi.fn() };
  const transactionService = { getTransactionsByItem: vi.fn() };

  function render(): void {
    fixture = TestBed.createComponent(ItemDetail);
    fixture.detectChanges();
    component = fixture.componentInstance;
  }

  beforeEach(() => {
    ChartMock.instances = [];
    vi.stubGlobal('Chart', ChartMock);
    itemService.getItems.mockReset().mockReturnValue(of(items));
    accountService.getAccounts.mockReset().mockReturnValue(of(accounts));
    transactionService.getTransactionsByItem.mockReset().mockReturnValue(of(transactions));

    TestBed.configureTestingModule({
      imports: [ItemDetail],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ id: 'milk' }) } },
        },
        { provide: ItemService, useValue: itemService },
        { provide: AccountService, useValue: accountService },
        { provide: TransactionService, useValue: transactionService },
      ],
    });
  });

  afterEach(() => vi.unstubAllGlobals());

  it('loads the item of the route and its transactions, oldest first', () => {
    render();

    expect(transactionService.getTransactionsByItem).toHaveBeenCalledWith('milk');
    expect(component.item()).toEqual(items[0]);
    expect(component.transactions().map((t) => t.id)).toEqual(['t1', 't2', 't3']);
    expect(component.loading()).toBe(false);
  });

  it('reports when the data cannot be loaded', () => {
    transactionService.getTransactionsByItem.mockReturnValue(throwError(() => httpError(500)));

    render();

    expect(component.errorMessage()).toBe('Failed to load item details. Please try again.');
    expect(component.loading()).toBe(false);
    expect(ChartMock.instances).toHaveLength(0);
  });

  it('counts only the lines of this item in a transaction', () => {
    render();

    expect(component.itemTotalForTx(transactions[1])).toBe(400);
  });

  it('adds up the spending on this item across every transaction', () => {
    render();

    expect(component.grandTotal).toBe(1350);
  });

  it('shows the currency in the header when every transaction uses the same one', () => {
    render();

    expect(component.headerCurrencyAlpha()).toBe('HUF');
  });

  it('hides the currency in the header when the transactions use different ones', () => {
    transactionService.getTransactionsByItem.mockReturnValue(
      of([...transactions, tx('t4', '2026-12-04T10:00:00Z', 'eur', [['milk', 2]])]),
    );

    render();

    expect(component.headerCurrencyAlpha()).toBeNull();
  });

  it('takes the currency of a transaction from its account', () => {
    render();

    expect(component.currencyAlpha(tx('t', '2026-12-01', 'eur', []))).toBe('EUR');
  });

  it('draws one chart point per day, with the spending of that day summed', () => {
    render();

    expect(ChartMock.instances).toHaveLength(1);
    const { data } = ChartMock.instances[0].config;
    expect(data.labels).toEqual(['Dec 1, 2026', 'Dec 3, 2026']);
    expect(data.datasets[0].data).toEqual([850, 500]);
  });

  it('draws no chart when the item has no transactions', () => {
    transactionService.getTransactionsByItem.mockReturnValue(of([]));

    render();

    expect(ChartMock.instances).toHaveLength(0);
    expect(fixture.nativeElement.textContent).toContain('No transactions yet');
  });

  it('destroys the chart when the page is left', () => {
    render();

    fixture.destroy();

    expect(ChartMock.instances[0].destroy).toHaveBeenCalled();
  });

  it('expands one transaction at a time', () => {
    render();

    component.toggleExpand('t1');
    component.toggleExpand('t2');
    expect(component.expandedTxId()).toBe('t2');

    component.toggleExpand('t2');
    expect(component.expandedTxId()).toBeNull();
  });

  it('goes back to the item list', () => {
    render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    component.goBack();

    expect(navigate).toHaveBeenCalledWith(['/items']);
  });
});
