import type { Account, Category, Rule, RuleDraft, RuleStage } from '../../api';

export const stageLabels: Record<RuleStage, string> = {
  Pre: 'First: tidy the bank text',
  Default: 'Then: name and categorise',
  Post: 'Last word',
};

const channelWords = new Set([
  'upi',
  'neft',
  'imps',
  'rtgs',
  'pos',
  'ach',
  'nach',
  'to',
  'by',
  'from',
  'transfer',
  'mb',
  'ib',
  'pcd',
  'cr',
  'dr',
]);

export function blankRule(): RuleDraft {
  return { name: '', stage: 'Default', when: {}, then: {} };
}

export function ruleFromReview(bankText: string, payee: string, categoryId: string | null): RuleDraft {
  const contains = bankText.toLowerCase().includes(payee.toLowerCase()) && payee.trim().length > 2 ? payee.trim() : merchantWords(bankText);
  return {
    name: payee.trim() || contains,
    stage: 'Default',
    when: { payeeContains: contains },
    then: { setPayee: payee.trim() || null, setCategoryId: categoryId },
  };
}

function merchantWords(bankText: string): string {
  const words = bankText.split(/[^\p{L}]+/u).filter((word) => word.length > 2 && !channelWords.has(word.toLowerCase()));
  return words.slice(0, 2).join(' ');
}

export function describeRule(rule: Rule | RuleDraft, accounts: Account[], categories: Category[]): string {
  const when: string[] = [];
  const { payeeContains, payeeStartsWith, payeeIs, payeeMatches, accountId, direction, amountAtLeast, amountAtMost } = rule.when;
  if (payeeContains) when.push(`payee contains “${payeeContains}”`);
  if (payeeStartsWith) when.push(`payee starts with “${payeeStartsWith}”`);
  if (payeeIs) when.push(`payee is “${payeeIs}”`);
  if (payeeMatches) when.push(`payee matches ${payeeMatches}`);
  if (accountId) when.push(`account is ${accounts.find((account) => account.id === accountId)?.name ?? 'another account'}`);
  if (direction) when.push(direction === 'Out' ? 'money goes out' : 'money comes in');
  if (amountAtLeast != null) when.push(`amount is at least ${amountAtLeast}`);
  if (amountAtMost != null) when.push(`amount is at most ${amountAtMost}`);

  const then: string[] = [];
  if (rule.then.setPayee) then.push(`payee “${rule.then.setPayee}”`);
  if (rule.then.setCategoryId)
    then.push(`category ${categories.find((category) => category.id === rule.then.setCategoryId)?.name ?? 'removed'}`);
  if (rule.then.addTags?.length) then.push(`tags ${rule.then.addTags.join(', ')}`);
  return `When ${when.join(' and ') || 'anything'}: ${then.join(', ') || 'nothing'}.`;
}
