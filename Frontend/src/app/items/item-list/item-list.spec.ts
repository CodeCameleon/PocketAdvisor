import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { ItemList } from './item-list';
import { ItemService } from '../../core/services/item';
import { UnitCategory } from '../../core/enums/unit-category';
import { CreateItemDialog } from '../create-item-dialog/create-item-dialog';
import { UpdateItemNameDialog } from '../update-item-name-dialog/update-item-name-dialog';
import { DeleteItemDialog } from '../delete-item-dialog/delete-item-dialog';

describe('ItemList', () => {
  const items = [
    { id: 'i1', name: 'Milk', unitCategory: UnitCategory.Volume },
    { id: 'i2', name: 'Bread', unitCategory: UnitCategory.Mass },
  ];

  let component: ItemList;
  let element: HTMLElement;
  const service = { getItems: vi.fn() };
  const dialog = { open: vi.fn() };

  function render(): void {
    const fixture = TestBed.createComponent(ItemList);
    fixture.detectChanges();
    component = fixture.componentInstance;
    element = fixture.nativeElement;
  }

  /** Makes the next dialog close with the given result. */
  function closeDialogWith(result: boolean): void {
    dialog.open.mockReturnValue({ afterClosed: () => of(result) });
  }

  beforeEach(() => {
    service.getItems.mockReset().mockReturnValue(of(items));
    dialog.open.mockReset();

    TestBed.configureTestingModule({
      imports: [ItemList],
      providers: [
        provideRouter([]),
        { provide: ItemService, useValue: service },
        { provide: MatDialog, useValue: dialog },
      ],
    });
  });

  it('loads and shows the items', () => {
    render();

    expect(service.getItems).toHaveBeenCalledTimes(1);
    expect(component.loading()).toBe(false);
    expect(component.items()).toEqual(items);
    for (const item of [
      { id: 'i1', name: 'Milk', unitCategory: UnitCategory.Volume },
      { id: 'i2', name: 'Bread', unitCategory: UnitCategory.Mass },
    ]) {
      expect(element.textContent).toContain(item.name);
    }
  });

  it('shows an error message when the items cannot be loaded', () => {
    service.getItems.mockReturnValue(throwError(() => new Error('offline')));

    render();

    expect(component.errorMessage()).toBe('Failed to load items. Please try again.');
    expect(component.loading()).toBe(false);
  });

  it('openCreateDialog opens CreateItemDialog and reloads the list when it closes with true', () => {
    render();
    closeDialogWith(true);

    component.openCreateDialog();

    expect(dialog.open).toHaveBeenCalledWith(CreateItemDialog, expect.any(Object));
    expect(service.getItems).toHaveBeenCalledTimes(2);
  });

  it('openCreateDialog does not reload the list when the dialog is cancelled', () => {
    render();
    closeDialogWith(false);

    component.openCreateDialog();

    expect(service.getItems).toHaveBeenCalledTimes(1);
  });

  it('openRenameDialog opens UpdateItemNameDialog and reloads the list when it closes with true', () => {
    render();
    closeDialogWith(true);

    component.openRenameDialog(items[0]);

    expect(dialog.open).toHaveBeenCalledWith(UpdateItemNameDialog, expect.any(Object));
    expect(dialog.open.mock.calls[0][1].data).toEqual({ id: items[0].id, name: items[0].name });
    expect(service.getItems).toHaveBeenCalledTimes(2);
  });

  it('openRenameDialog does not reload the list when the dialog is cancelled', () => {
    render();
    closeDialogWith(false);

    component.openRenameDialog(items[0]);

    expect(service.getItems).toHaveBeenCalledTimes(1);
  });

  it('openDeleteDialog opens DeleteItemDialog and reloads the list when it closes with true', () => {
    render();
    closeDialogWith(true);

    component.openDeleteDialog(items[0]);

    expect(dialog.open).toHaveBeenCalledWith(DeleteItemDialog, expect.any(Object));
    expect(dialog.open.mock.calls[0][1].data).toEqual({ id: items[0].id, name: items[0].name });
    expect(service.getItems).toHaveBeenCalledTimes(2);
  });

  it('openDeleteDialog does not reload the list when the dialog is cancelled', () => {
    render();
    closeDialogWith(false);

    component.openDeleteDialog(items[0]);

    expect(service.getItems).toHaveBeenCalledTimes(1);
  });

  it('openDetail navigates to the page of the item', () => {
    render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    component.openDetail(items[0]);

    expect(navigate).toHaveBeenCalledWith(['/items', 'i1']);
  });

  it('has a readable label for every unit category', () => {
    render();

    expect(component.unitCategoryLabel(UnitCategory.DataSize)).toBe('DataSize');
    expect(component.unitCategoryLabel(99 as UnitCategory)).toBe('Unknown');
  });

  it('has a specific icon for every unit category except uncategorized', () => {
    render();
    const categories = Object.values(UnitCategory).filter(
      (v): v is UnitCategory => typeof v === 'number',
    );
    const icons = categories.map((c) => component.unitCategoryIcon(c));

    expect(component.unitCategoryIcon(UnitCategory.Uncategorized)).toBe('category');
    expect(new Set(icons).size).toBe(categories.length);
  });
});
