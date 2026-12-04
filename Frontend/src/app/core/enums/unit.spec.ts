import { describe, expect, it } from 'vitest';

import { Unit, UNIT_LABELS } from './unit';
import { UnitCategory } from './unit-category';

const units = Object.values(Unit).filter((v): v is Unit => typeof v === 'number');

describe('Unit', () => {
  it('has a non-empty label for every unit', () => {
    for (const unit of units) {
      expect(UNIT_LABELS[unit], `label of ${Unit[unit]}`).toBeTruthy();
    }
  });

  it('has a different label for every unit', () => {
    const labels = units.map((unit) => UNIT_LABELS[unit]);

    expect(new Set(labels).size).toBe(labels.length);
  });

  // The transaction dialog finds the units of a category by their hundred range
  // (Length 101-199, Mass 201-299, ...), so every unit must stay in the range of a category.
  it('keeps every unit inside the hundred range of an existing unit category', () => {
    const categories = Object.values(UnitCategory).filter((v) => typeof v === 'number');

    for (const unit of units) {
      const category = unit < 100 ? UnitCategory.Uncategorized : Math.floor(unit / 100) + 1;
      expect(categories, `category of ${Unit[unit]}`).toContain(category);
    }
  });
});
