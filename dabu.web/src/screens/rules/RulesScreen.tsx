import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { useSearchParams } from 'react-router';
import { ArrowDown, ArrowUp, Plus, Trash } from '@phosphor-icons/react';
import { api, type Rule, type RuleDraft, type RulePreview, type RuleStage } from '../../api';
import { useAppData } from '../../AppData';
import { categoryOptions, categoryTree } from '../../categoryTree';
import { Disclosure } from '../../components/Disclosure';
import { ErrorText } from '../../components/ErrorText';
import { Field } from '../../components/Field';
import { Title } from '../../components/Title';
import { SelectField } from '../../components/SelectField';
import { Sheet } from '../../components/Sheet';
import { failureText } from '../../failure';
import { uuidv7 } from '../../ids';
import { blankRule, describeRule, ruleFromReview, stageLabels } from './ruleText';

const stages: RuleStage[] = ['Pre', 'Default', 'Post'];

type Editing = { id: string; draft: RuleDraft };

export function RulesScreen() {
  const { accounts, categories } = useAppData();
  const [searchParams, setSearchParams] = useSearchParams();
  const [rules, setRules] = useState<Rule[]>([]);
  const [editing, setEditing] = useState<Editing | undefined>(() => {
    const from = searchParams.get('from');
    return from === null
      ? undefined
      : { id: uuidv7(), draft: ruleFromReview(from, searchParams.get('payee') ?? '', searchParams.get('category')) };
  });
  const [preview, setPreview] = useState<RulePreview>();
  const [error, setError] = useState<string>();

  const load = useCallback(() => {
    api
      .rules()
      .then(setRules)
      .catch((failure: unknown) => setError(failureText(failure)));
  }, []);

  useEffect(load, [load]);

  useEffect(() => {
    if (searchParams.has('from')) {
      setSearchParams({}, { replace: true });
    }
  }, [searchParams, setSearchParams]);

  async function attempt(action: () => Promise<void>) {
    try {
      await action();
      setError(undefined);
    } catch (failure) {
      setError(failureText(failure));
    }
  }

  async function move(rule: Rule, offset: number) {
    const inStage = rules.filter((candidate) => candidate.stage === rule.stage).map((candidate) => candidate.id);
    const index = inStage.indexOf(rule.id);
    const target = index + offset;
    if (target < 0 || target >= inStage.length) {
      return;
    }
    [inStage[index], inStage[target]] = [inStage[target], inStage[index]];
    await attempt(async () => setRules(await api.reorderRules(rule.stage, inStage)));
  }

  const usedStages = stages.filter((stage) => rules.some((rule) => rule.stage === stage));

  return (
    <>
      <div className="page-head">
        <Title
          level={1}
          help={<>Rules run on everything you import, from top to bottom. Without one, Dabu suggests the category you chose last time.</>}
        >
          Rules
        </Title>
        <button className="button button-primary" type="button" onClick={() => setEditing({ id: uuidv7(), draft: blankRule() })}>
          <Plus size={18} />
          Add rule
        </button>
      </div>
      {!editing && <ErrorText>{error}</ErrorText>}

      {rules.length === 0 && <p className="empty">Tell Dabu once, and it sorts the rest. Try &ldquo;Swiggy is always Eating out&rdquo;.</p>}

      {usedStages.map((stage) => {
        const inStage = rules.filter((rule) => rule.stage === stage);
        return (
          <section key={stage} className="section" aria-label={stageLabels[stage]}>
            {(usedStages.length > 1 || stage !== 'Default') && <h2 className="section-title">{stageLabels[stage]}</h2>}
            <ol className="rows group">
              {inStage.map((rule, index) => (
                <li key={rule.id} className="row row-wrap">
                  <button
                    className="row-text row-open"
                    type="button"
                    onClick={() =>
                      setEditing({ id: rule.id, draft: { name: rule.name, stage: rule.stage, when: rule.when, then: rule.then } })
                    }
                  >
                    {rule.name}
                    <small>{describeRule(rule, accounts, categories)}</small>
                  </button>
                  <span className="row-actions">
                    {inStage.length > 1 && (
                      <>
                        <button
                          className="icon-button"
                          type="button"
                          aria-label={`Move ${rule.name} up`}
                          disabled={index === 0}
                          onClick={() => move(rule, -1)}
                        >
                          <ArrowUp size={18} />
                        </button>
                        <button
                          className="icon-button"
                          type="button"
                          aria-label={`Move ${rule.name} down`}
                          disabled={index === inStage.length - 1}
                          onClick={() => move(rule, 1)}
                        >
                          <ArrowDown size={18} />
                        </button>
                      </>
                    )}
                    <button
                      className="icon-button"
                      type="button"
                      aria-label={`Remove ${rule.name}`}
                      onClick={() => attempt(async () => (await api.removeRule(rule.id), load()))}
                    >
                      <Trash size={18} />
                    </button>
                  </span>
                </li>
              ))}
            </ol>
          </section>
        );
      })}

      {editing && (
        <Sheet
          title={rules.some((rule) => rule.id === editing.id) ? 'Edit rule' : 'New rule'}
          onClosed={() => {
            setEditing(undefined);
            setPreview(undefined);
            setError(undefined);
          }}
        >
          {(close) => (
            <RuleForm
              editing={editing}
              preview={preview}
              error={error}
              onPreview={(draft) => attempt(async () => setPreview(await api.previewRule(draft)))}
              onSave={(draft) =>
                attempt(async () => {
                  await api.saveRule(editing.id, draft);
                  close();
                  load();
                })
              }
            />
          )}
        </Sheet>
      )}
    </>
  );
}

type RuleFormProps = {
  editing: Editing;
  preview: RulePreview | undefined;
  error: string | undefined;
  onPreview: (draft: RuleDraft) => void;
  onSave: (draft: RuleDraft) => void;
};

function RuleForm({ editing, preview, error, onPreview, onSave }: RuleFormProps) {
  const { accounts, categories } = useAppData();
  const { when, then } = editing.draft;

  function read(form: HTMLFormElement): RuleDraft {
    const data = new FormData(form);
    const text = (name: string) => String(data.get(name) ?? '').trim() || null;
    const number = (name: string) => (text(name) === null ? null : Number(text(name)));
    return {
      name: text('name') ?? text('setPayee') ?? text('payeeContains') ?? 'Rule',
      stage: String(data.get('stage')) as RuleStage,
      when: {
        payeeContains: text('payeeContains'),
        payeeStartsWith: text('payeeStartsWith'),
        payeeIs: text('payeeIs'),
        payeeMatches: text('payeeMatches'),
        accountId: text('accountId'),
        direction: text('direction') as 'Out' | 'In' | null,
        amountAtLeast: number('amountAtLeast'),
        amountAtMost: number('amountAtMost'),
      },
      then: {
        setPayee: text('setPayee'),
        setCategoryId: text('setCategoryId'),
        addTags: (text('addTags') ?? '')
          .split(',')
          .map((tag) => tag.trim())
          .filter((tag) => tag.length > 0),
      },
    };
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    onSave(read(event.currentTarget));
  }

  const usesMore =
    editing.draft.stage !== 'Default' ||
    [when.payeeStartsWith, when.payeeIs, when.payeeMatches, when.accountId, when.direction, when.amountAtLeast, when.amountAtMost].some(
      (condition) => condition != null,
    );

  return (
    <form className="form" onSubmit={submit} aria-label="Rule">
      <Field
        label="When the payee contains"
        name="payeeContains"
        maxLength={200}
        defaultValue={when.payeeContains ?? ''}
        placeholder="swiggy"
        autoComplete="off"
      />
      <SelectField
        label="Put it in"
        name="setCategoryId"
        defaultValue={then.setCategoryId ?? ''}
        options={[{ value: '', label: 'Leave the category alone' }, ...categoryOptions(categoryTree(categories))]}
      />
      <Field
        label="Call it"
        name="setPayee"
        maxLength={200}
        defaultValue={then.setPayee ?? ''}
        placeholder="Swiggy"
        autoComplete="off"
        help="Replaces the text your bank uses with a name you recognise."
      />
      <Field label="Add tags" name="addTags" defaultValue={(then.addTags ?? []).join(', ')} placeholder="work, travel" autoComplete="off" />

      <Disclosure summary="More conditions" startsOpen={usesMore}>
        <div className="field-pair">
          <Field label="Payee starts with" name="payeeStartsWith" maxLength={200} defaultValue={when.payeeStartsWith ?? ''} />
          <Field label="Payee is exactly" name="payeeIs" maxLength={200} defaultValue={when.payeeIs ?? ''} />
          <SelectField
            label="Account"
            name="accountId"
            defaultValue={when.accountId ?? ''}
            options={[{ value: '', label: 'Any account' }, ...accounts.map((account) => ({ value: account.id, label: account.name }))]}
          />
          <SelectField
            label="Direction"
            name="direction"
            defaultValue={when.direction ?? ''}
            options={[
              { value: '', label: 'Money out or in' },
              { value: 'Out', label: 'Money out' },
              { value: 'In', label: 'Money in' },
            ]}
          />
          <Field label="Amount from" name="amountAtLeast" type="number" min={0} step="any" defaultValue={when.amountAtLeast ?? ''} />
          <Field label="Amount up to" name="amountAtMost" type="number" min={0} step="any" defaultValue={when.amountAtMost ?? ''} />
        </div>
        <Field
          label="Payee matches a pattern"
          name="payeeMatches"
          maxLength={200}
          defaultValue={when.payeeMatches ?? ''}
          placeholder="^upi/.*pharmacy"
          help="A regular expression, for the tricky ones."
        />
        <div className="field-pair">
          <SelectField
            label="Runs"
            name="stage"
            defaultValue={editing.draft.stage}
            options={stages.map((stage) => ({ value: stage, label: stageLabels[stage] }))}
            help="Most rules run in the middle. Run one first to tidy bank text, or last to overrule the others."
          />
          <Field label="Rule name" name="name" maxLength={80} defaultValue={editing.draft.name} placeholder="Optional" />
        </div>
      </Disclosure>

      {preview && (
        <p className="notice" role="status">
          Matches {preview.matching} of {preview.checked} waiting for review
          {preview.examples.length > 0 && `, like ${preview.examples[0]}`}.
        </p>
      )}
      <ErrorText>{error}</ErrorText>
      <div className="sheet-actions">
        <button
          className="button button-quiet"
          type="button"
          onClick={(event) => event.currentTarget.form && onPreview(read(event.currentTarget.form))}
        >
          Try it
        </button>
        <button className="button button-primary" type="submit">
          Save
        </button>
      </div>
    </form>
  );
}
