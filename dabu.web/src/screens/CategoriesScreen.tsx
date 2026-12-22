import { useCallback, useMemo, useState, type FormEvent } from 'react';
import { api, type Category } from '../api';
import { useAppData } from '../AppData';
import { categoryTree, type CategoryNode } from '../categoryTree';
import { UndoToast } from '../components/UndoToast';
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
      setMessage(failure instanceof Error ? failure.message : String(failure));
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
      <form className="settings-section panel-row" onSubmit={add} aria-label="New category">
        <label className="entry-field">
          <span>New category</span>
          <input name="name" required maxLength={64} />
        </label>
        <label className="entry-field">
          <span>Inside</span>
          <ParentSelect name="parentId" tree={tree} />
        </label>
        <button className="button button-primary" type="submit">
          Add
        </button>
      </form>
      {message && (
        <p className="error" role="alert">
          {message}
        </p>
      )}
      <ul className="category-list">
        {tree.map((category) => (
          <CategoryRow
            key={category.id}
            category={category}
            tree={tree}
            onChange={(name, parentId) => run(() => api.changeCategory(category.id, name, parentId))}
            onRemove={() => remove(category)}
          />
        ))}
      </ul>
      {tree.length === 0 && <p className="lead">No categories yet. Add groups like Food or Home, then smaller ones inside them.</p>}
      {removed && <UndoToast message={`${removed.name} removed.`} onUndo={undoRemove} onDismiss={dismissRemoved} />}
    </>
  );
}

function ParentSelect({
  name,
  tree,
  value,
  exclude,
  onChange,
}: {
  name?: string;
  tree: CategoryNode[];
  value?: string;
  exclude?: string;
  onChange?: (value: string) => void;
}) {
  const excluded = new Set<string>();
  if (exclude) {
    const excludedPath = tree.find((category) => category.id === exclude)?.path ?? '';
    tree
      .filter((category) => category.path === excludedPath || category.path.startsWith(`${excludedPath} › `))
      .forEach((category) => excluded.add(category.id));
  }

  return (
    <select name={name} aria-label="Inside" value={value} onChange={onChange && ((event) => onChange(event.target.value))}>
      <option value="">Top level</option>
      {tree
        .filter((category) => !excluded.has(category.id))
        .map((category) => (
          <option key={category.id} value={category.id}>
            {'\u2003'.repeat(category.depth)}
            {category.name}
          </option>
        ))}
    </select>
  );
}

function CategoryRow({
  category,
  tree,
  onChange,
  onRemove,
}: {
  category: CategoryNode;
  tree: CategoryNode[];
  onChange: (name: string, parentId: string | null) => Promise<boolean>;
  onRemove: () => void;
}) {
  const [name, setName] = useState(category.name);

  return (
    <li style={{ paddingInlineStart: `${category.depth * 24}px` }}>
      <input
        aria-label={`Name of ${category.path}`}
        value={name}
        maxLength={64}
        onChange={(event) => setName(event.target.value)}
        onBlur={() => name !== category.name && onChange(name, category.parentId)}
      />
      <ParentSelect
        tree={tree}
        value={category.parentId ?? ''}
        exclude={category.id}
        onChange={(parentId) => onChange(name, parentId || null)}
      />
      <button className="button button-quiet" type="button" onClick={onRemove}>
        Remove
      </button>
    </li>
  );
}
