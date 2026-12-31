import { describe, expect, it } from 'vitest';
import { describeRule, ruleFromReview } from './ruleText';

describe('rule text', () => {
  it('starts a rule from a reviewed row with the name the person gave it', () => {
    expect(ruleFromReview('UPI/Example Pharmacy/610111111111/Medicines', 'Example Pharmacy', 'health')).toEqual({
      name: 'Example Pharmacy',
      stage: 'Default',
      when: { payeeContains: 'Example Pharmacy' },
      then: { setPayee: 'Example Pharmacy', setCategoryId: 'health' },
    });
  });

  it('falls back to the first words of the bank text that name the merchant', () => {
    expect(ruleFromReview('UPI-GREEN LEAF GROCERS-610123456789', 'Groceries', null).when.payeeContains).toBe('GREEN LEAF');
  });

  it('describes a rule in one sentence', () => {
    const rule = {
      name: 'Medicines',
      stage: 'Default' as const,
      when: { payeeIs: 'Example Pharmacy', direction: 'Out' as const },
      then: { setCategoryId: 'health', addTags: ['health'] },
    };

    expect(describeRule(rule, [], [{ id: 'health', parentId: null, name: 'Health' }])).toBe(
      'If payee is “Example Pharmacy” and money goes out, set category Health, tags health',
    );
  });
});
