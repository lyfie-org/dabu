import { useCallback, useMemo, useState, type FormEvent } from 'react';
import { Trash } from '@phosphor-icons/react';
import { api, type Category } from '../api';
import { useAppData } from '../AppData';
import { categoryOptions, categoryTree, type CategoryNode } from '../categoryTree';
import { ErrorText } from '../components/ErrorText';
import { Field } from '../components/Field';
import type { Option } from '../components/options';
import { Select } from '../components/Select';
import { SelectField } from '../components/SelectField';
import { UndoToast } from '../components/UndoToast';
import { failureText } from '../failure';
import { uuidv7 } from '../ids';

export function CategoriesScreen() {
  const { categories, reloadCategories } = useAppData();
  const tree = useMemo(() => categoryTree(categories), [categories]);
  const [message, setMessage] = useState<string>();
  const [removed, setRemoved] = useState<Category | null>(null);
  const dismissRemoved = useCallback(() => setRemoved(null), []);

  async function run(action: () => Promise<unknown>) {
    try {
      await action();
      setMessage(undefined);
      await reloadCategories();
      return true;
    } catch (failure) {
      setMessage(failureText(failure));
      return false;
    }
  }

  async function add(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = event.currentTarget;
    const values = new FormData(form);
    const parentId = String(values.get('parentId')) || null;
    if (await run(() => api.createCategory({ id: uuidv7(), name: String(values.get('name')), parentId }))) {
      form.reset();
    }
  }

  async function remove(category: CategoryNode) {
    if (await run(() => api.removeCategory(category.id))) {
      setRemoved(category);
    }
  }

  async function undoRemove() {
    if (removed) {
      await run(() => api.createCategory({ id: removed.id, name: removed.name, parentId: removed.parentId }));
      setRemoved(null);
    }
  }

  return (
    <>
      <h1>Categories</h1>
      <form className="card inline-fields" onSubmit={add} aria-label="New category">
        <Field label="New category" name="name" required maxLength={64} placeholder="Groceries" autoComplete="off" />
        <SelectField label="Inside" name="parentId" options={parentOptions(tree)} />
        <button className="button button-primary" type="submit">
          Add
        </button>
      </form>
      <ErrorText>{message}</ErrorText>
      {tree.length === 0 ? (
        <p className="empty">Start broad, like Food or Home. Add smaller ones inside them later.</p>
      ) : (
        <ul className="rows group">
          {tree.map((category) => (
            <CategoryRow
              key={`${category.id}-${category.name}`}
              category={category}
              tree={tree}
              onChange={(name, parentId) => run(() => api.changeCategory(category.id, name, parentId))}
              onRemove={() => remove(category)}
            />
          ))}
        </ul>
      )}
      {removed && <UndoToast message={`${removed.name} removed`} onUndo={undoRemove} onDismiss={dismissRemoved} />}
    </>
  );
}

function parentOptions(tree: CategoryNode[], exclude?: CategoryNode): Option[] {
  const available = exclude
    ? tree.filter((category) => category.path !== exclude.path && !category.path.startsWith(`${exclude.path} › `))
    : tree;
  return [{ value: '', label: 'Top level' }, ...categoryOptions(available)];
}

type CategoryRowProps = {
  category: CategoryNode;
  tree: CategoryNode[];
  onChange: (name: string, parentId: string | null) => Promise<boolean>;
  onRemove: () => void;
};

function CategoryRow({ category, tree, onChange, onRemove }: CategoryRowProps) {
  const [name, setName] = useState(category.name);

  return (
    <li className="row category-row" style={{ paddingInlineStart: `${16 + category.depth * 28}px` }}>
      <input
        className="bare-input"
        aria-label={`Name of ${category.path}`}
        value={name}
        maxLength={64}
        onChange={(event) => setName(event.target.value)}
        onKeyDown={(event) => event.key === 'Enter' && event.currentTarget.blur()}
        onBlur={() => name !== category.name && onChange(name, category.parentId)}
      />
      <Select
        label={`Move ${category.name} inside`}
        size="small"
        options={parentOptions(tree, category)}
        value={category.parentId ?? ''}
        onChange={(parentId) => onChange(name, parentId || null)}
      />
      <button className="icon-button" type="button" aria-label={`Remove ${category.name}`} title="Remove" onClick={onRemove}>
        <Trash size={18} />
      </button>
    </li>
  );
}
