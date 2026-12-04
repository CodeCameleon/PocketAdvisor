import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { GlobalCategoryList } from './global-category-list';
import { CategoryService } from '../../core/services/category';
import { CreateGlobalCategoryDialog } from '../create-global-category-dialog/create-global-category-dialog';
import { UpdateGlobalCategoryNameDialog } from '../update-global-category-name-dialog/update-global-category-name-dialog';
import { DeleteGlobalCategoryDialog } from '../delete-global-category-dialog/delete-global-category-dialog';

describe('GlobalCategoryList', () => {
  const categories = [
    { id: 'c1', name: 'Food', isGlobal: true },
    { id: 'c2', name: 'Hobby', isGlobal: false },
  ];

  let component: GlobalCategoryList;
  let element: HTMLElement;
  const service = { getCategories: vi.fn() };
  const dialog = { open: vi.fn() };

  function render(): void {
    const fixture = TestBed.createComponent(GlobalCategoryList);
    fixture.detectChanges();
    component = fixture.componentInstance;
    element = fixture.nativeElement;
  }

  /** Makes the next dialog close with the given result. */
  function closeDialogWith(result: boolean): void {
    dialog.open.mockReturnValue({ afterClosed: () => of(result) });
  }

  beforeEach(() => {
    service.getCategories.mockReset().mockReturnValue(of(categories));
    dialog.open.mockReset();

    TestBed.configureTestingModule({
      imports: [GlobalCategoryList],
      providers: [
        provideRouter([]),
        { provide: CategoryService, useValue: service },
        { provide: MatDialog, useValue: dialog },
      ],
    });
  });

  it('loads and shows the categories', () => {
    render();

    expect(service.getCategories).toHaveBeenCalledTimes(1);
    expect(component.loading()).toBe(false);
    // The admin page only manages the global categories.
    expect(component.categories()).toEqual([categories[0]]);
    expect(element.textContent).not.toContain('Hobby');
    for (const category of categories.filter((c) => c.isGlobal)) {
      expect(element.textContent).toContain(category.name);
    }
  });

  it('shows an error message when the categories cannot be loaded', () => {
    service.getCategories.mockReturnValue(throwError(() => new Error('offline')));

    render();

    expect(component.errorMessage()).toBe('Failed to load categories. Please try again.');
    expect(component.loading()).toBe(false);
  });

  it('openCreateDialog opens CreateGlobalCategoryDialog and reloads the list when it closes with true', () => {
    render();
    closeDialogWith(true);

    component.openCreateDialog();

    expect(dialog.open).toHaveBeenCalledWith(CreateGlobalCategoryDialog, expect.any(Object));
    expect(service.getCategories).toHaveBeenCalledTimes(2);
  });

  it('openCreateDialog does not reload the list when the dialog is cancelled', () => {
    render();
    closeDialogWith(false);

    component.openCreateDialog();

    expect(service.getCategories).toHaveBeenCalledTimes(1);
  });

  it('openRenameDialog opens UpdateGlobalCategoryNameDialog and reloads the list when it closes with true', () => {
    render();
    closeDialogWith(true);

    component.openRenameDialog(categories[0]);

    expect(dialog.open).toHaveBeenCalledWith(UpdateGlobalCategoryNameDialog, expect.any(Object));
    expect(dialog.open.mock.calls[0][1].data).toEqual({
      id: categories[0].id,
      name: categories[0].name,
    });
    expect(service.getCategories).toHaveBeenCalledTimes(2);
  });

  it('openRenameDialog does not reload the list when the dialog is cancelled', () => {
    render();
    closeDialogWith(false);

    component.openRenameDialog(categories[0]);

    expect(service.getCategories).toHaveBeenCalledTimes(1);
  });

  it('openDeleteDialog opens DeleteGlobalCategoryDialog and reloads the list when it closes with true', () => {
    render();
    closeDialogWith(true);

    component.openDeleteDialog(categories[0]);

    expect(dialog.open).toHaveBeenCalledWith(DeleteGlobalCategoryDialog, expect.any(Object));
    expect(dialog.open.mock.calls[0][1].data).toEqual({
      id: categories[0].id,
      name: categories[0].name,
    });
    expect(service.getCategories).toHaveBeenCalledTimes(2);
  });

  it('openDeleteDialog does not reload the list when the dialog is cancelled', () => {
    render();
    closeDialogWith(false);

    component.openDeleteDialog(categories[0]);

    expect(service.getCategories).toHaveBeenCalledTimes(1);
  });
});
