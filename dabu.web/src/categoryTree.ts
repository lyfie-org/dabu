import type { Category } from './api';

export type CategoryNode = Category & {
  depth: number;
  path: string;
};

export function categoryTree(categories: Category[]): CategoryNode[] {
  const children = new Map<string | null, Category[]>();
  for (const category of categories) {
    const siblings = children.get(category.parentId) ?? [];
    siblings.push(category);
    children.set(category.parentId, siblings);
  }

  const ordered: CategoryNode[] = [];
  const visit = (parentId: string | null, depth: number, parentPath: string) => {
    const siblings = [...(children.get(parentId) ?? [])].sort((first, second) => first.name.localeCompare(second.name));
    for (const category of siblings) {
      const path = parentPath ? `${parentPath} › ${category.name}` : category.name;
      ordered.push({ ...category, depth, path });
      visit(category.id, depth + 1, path);
    }
  };
  visit(null, 0, '');
  return ordered;
}
