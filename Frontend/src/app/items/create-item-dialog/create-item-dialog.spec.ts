import { TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { UnitCategory } from '../../core/enums/unit-category';
import { CreateItemDialog } from './create-item-dialog';
import { ItemService } from '../../core/services/item';
import { createDialogRefMock, httpError } from '../../../testing/test-helpers';

describe('CreateItemDialog', () => {
  let component: CreateItemDialog;
  let dialogRef: ReturnType<typeof createDialogRefMock>;
  const service = { createItem: vi.fn() };

  beforeEach(() => {
    dialogRef = createDialogRefMock();
    service.createItem.mockReset().mockReturnValue(of(undefined));

    TestBed.configureTestingModule({
      imports: [CreateItemDialog],
      providers: [
        { provide: MatDialogRef, useValue: dialogRef },
        { provide: ItemService, useValue: service },
      ],
    });
    const fixture = TestBed.createComponent(CreateItemDialog);
    fixture.detectChanges();
    component = fixture.componentInstance;
  });

  it('starts with the uncategorized unit category', () => {
    expect(component.form.controls.unitCategory.value).toBe(UnitCategory.Uncategorized);
  });

  it('offers every unit category exactly once', () => {
    const offered = component.unitCategoryOptions.map((o) => o.value).sort((a, b) => a - b);
    const all = Object.values(UnitCategory)
      .filter((v): v is UnitCategory => typeof v === 'number')
      .sort((a, b) => a - b);

    expect(offered).toEqual(all);
  });

  it('creates the item and closes with true', () => {
    component.form.setValue({ name: 'Milk', unitCategory: UnitCategory.Volume });

    component.onSubmit();

    expect(service.createItem).toHaveBeenCalledWith({
      name: 'Milk',
      unitCategory: UnitCategory.Volume,
    });
    expect(dialogRef.close).toHaveBeenCalledWith(true);
    expect(component.loading()).toBe(false);
  });

  it('shows a validation error of the backend on the name field and stays open', () => {
    service.createItem.mockReturnValue(
      throwError(() => httpError(400, { errors: { Name: ['The name is too long.'] } })),
    );

    component.onSubmit();

    expect(component.form.controls.name.errors).toEqual({ serverError: 'The name is too long.' });
    expect(component.loading()).toBe(false);
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('shows a general message when the name is already taken', () => {
    service.createItem.mockReturnValue(throwError(() => httpError(409)));

    component.onSubmit();

    expect(component.errorMessage()).toBe('A conflict occurred. This resource may already exist.');
    expect(dialogRef.close).not.toHaveBeenCalled();
  });

  it('closes with false on cancel without saving', () => {
    component.onCancel();

    expect(dialogRef.close).toHaveBeenCalledWith(false);
    expect(service.createItem).not.toHaveBeenCalled();
  });
});
