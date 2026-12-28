import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { useSearchParams } from 'react-router';
import { api, type Rule, type RuleDraft, type RulePreview, type RuleStage } from '../../api';
import { useAppData } from '../../AppData';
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
      .catch((failure: unknown) => setError(failure instanceof Error ? failure.message : String(failure)));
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
      setError(failure instanceof Error ? failure.message : String(failure));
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

  return (
    <>
      <div className="panel-row">
        <h1>Rules</h1>
        {!editing && (
          <button className="button button-primary" type="button" onClick={() => setEditing({ id: uuidv7(), draft: blankRule() })}>
            Add a rule
          </button>
        )}
      </div>
      <p className="lead">
        Rules fill in the payee, category and tags of rows waiting for review. They run in three stages, each in the order shown, and a
        later rule can change what an earlier one set. When no rule sets a category, Dabu suggests what you chose last time for the same
        payee.
      </p>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {editing && (
        <RuleForm
          key={editing.id}
          editing={editing}
          preview={preview}
          onPreview={(draft) => attempt(async () => setPreview(await api.previewRule(draft)))}
          onSave={(draft) =>
            attempt(async () => {
              await api.saveRule(editing.id, draft);
              setEditing(undefined);
              setPreview(undefined);
              load();
            })
          }
          onCancel={() => {
            setEditing(undefined);
            setPreview(undefined);
          }}
        />
      )}
      {stages.map((stage) => {
        const inStage = rules.filter((rule) => rule.stage === stage);
        return (
          <section key={stage} className="settings-section" aria-labelledby={`stage-${stage}`}>
            <h2 id={`stage-${stage}`}>{stageLabels[stage]}</h2>
            {inStage.length === 0 ? (
              <p className="faint">No rules here yet.</p>
            ) : (
              <ol className="rule-list">
                {inStage.map((rule, index) => (
                  <li key={rule.id}>
                    <div>
                      <strong>{rule.name}</strong>
                      <p className="faint">{describeRule(rule, accounts, categories)}</p>
                    </div>
                    <div className="form-actions">
                      <button className="button button-quiet" type="button" disabled={index === 0} onClick={() => move(rule, -1)}>
                        Earlier
                      </button>
                      <button
                        className="button button-quiet"
                        type="button"
                        disabled={index === inStage.length - 1}
                        onClick={() => move(rule, 1)}
                      >
                        Later
                      </button>
                      <button
                        className="button button-quiet"
                        type="button"
                        onClick={() =>
                          setEditing({ id: rule.id, draft: { name: rule.name, stage: rule.stage, when: rule.when, then: rule.then } })
                        }
                      >
                        Change
                      </button>
                      <button
                        className="button button-quiet"
                        type="button"
                        onClick={() => attempt(async () => (await api.removeRule(rule.id), load()))}
                      >
                        Remove
                      </button>
                    </div>
                  </li>
                ))}
              </ol>
            )}
          </section>
        );
      })}
    </>
  );
}

type RuleFormProps = {
  editing: Editing;
  preview: RulePreview | undefined;
  onPreview: (draft: RuleDraft) => void;
  onSave: (draft: RuleDraft) => void;
  onCancel: () => void;
};

function RuleForm({ editing, preview, onPreview, onSave, onCancel }: RuleFormProps) {
  const { accounts, categories } = useAppData();
  const { when, then } = editing.draft;

  function read(form: HTMLFormElement): RuleDraft {
    const data = new FormData(form);
    const text = (name: string) => String(data.get(name) ?? '').trim() || null;
    const number = (name: string) => (text(name) === null ? null : Number(text(name)));
    return {
      name: text('name') ?? '',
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

  return (
    <form className="settings-section form settings-form" onSubmit={submit} aria-label="Rule">
      <label className="entry-field">
        <span>Name</span>
        <input name="name" required maxLength={80} defaultValue={editing.draft.name} />
      </label>
      <label className="entry-field">
        <span>Stage</span>
        <select name="stage" defaultValue={editing.draft.stage}>
          {stages.map((stage) => (
            <option key={stage} value={stage}>
              {stageLabels[stage]}
            </option>
          ))}
        </select>
      </label>
      <h3 className="form-heading">When</h3>
      <label className="entry-field">
        <span>Payee contains</span>
        <input name="payeeContains" maxLength={200} defaultValue={when.payeeContains ?? ''} />
      </label>
      <label className="entry-field">
        <span>Payee starts with</span>
        <input name="payeeStartsWith" maxLength={200} defaultValue={when.payeeStartsWith ?? ''} />
      </label>
      <label className="entry-field">
        <span>Payee is exactly</span>
        <input name="payeeIs" maxLength={200} defaultValue={when.payeeIs ?? ''} />
      </label>
      <label className="entry-field">
        <span>Payee matches pattern</span>
        <input name="payeeMatches" maxLength={200} defaultValue={when.payeeMatches ?? ''} placeholder="^upi/.*pharmacy" />
      </label>
      <label className="entry-field">
        <span>Account</span>
        <select name="accountId" defaultValue={when.accountId ?? ''}>
          <option value="">Any account</option>
          {accounts.map((account) => (
            <option key={account.id} value={account.id}>
              {account.name}
            </option>
          ))}
        </select>
      </label>
      <label className="entry-field">
        <span>Money</span>
        <select name="direction" defaultValue={when.direction ?? ''}>
          <option value="">Out or in</option>
          <option value="Out">Going out</option>
          <option value="In">Coming in</option>
        </select>
      </label>
      <label className="entry-field">
        <span>Amount at least</span>
        <input name="amountAtLeast" type="number" min={0} step="any" defaultValue={when.amountAtLeast ?? ''} />
      </label>
      <label className="entry-field">
        <span>Amount at most</span>
        <input name="amountAtMost" type="number" min={0} step="any" defaultValue={when.amountAtMost ?? ''} />
      </label>
      <h3 className="form-heading">Then</h3>
      <label className="entry-field">
        <span>Set payee to</span>
        <input name="setPayee" maxLength={200} defaultValue={then.setPayee ?? ''} />
      </label>
      <label className="entry-field">
        <span>Category</span>
        <select name="setCategoryId" defaultValue={then.setCategoryId ?? ''}>
          <option value="">Leave as it is</option>
          {[...categories]
            .sort((first, second) => first.name.localeCompare(second.name))
            .map((category) => (
              <option key={category.id} value={category.id}>
                {category.name}
              </option>
            ))}
        </select>
      </label>
      <label className="entry-field">
        <span>Add tags, separated by commas</span>
        <input name="addTags" defaultValue={(then.addTags ?? []).join(', ')} />
      </label>
      {preview && (
        <p className="form-note" role="status">
          Matches {preview.matching} of the {preview.checked} rows waiting for review
          {preview.examples.length > 0 && `, such as ${preview.examples.join('; ')}`}.
        </p>
      )}
      <div className="form-actions">
        <button className="button button-primary" type="submit">
          Save rule
        </button>
        <button
          className="button button-quiet"
          type="button"
          onClick={(event) => event.currentTarget.form && onPreview(read(event.currentTarget.form))}
        >
          Try on waiting rows
        </button>
        <button className="button button-quiet" type="button" onClick={onCancel}>
          Cancel
        </button>
      </div>
      <p className="faint form-note">
        Payee conditions compare the payee as earlier rules left it, ignoring capitals. Amounts are in the account&apos;s currency, without
        a sign.
      </p>
    </form>
  );
}
