export type Option = {
  value: string;
  label: string;
  path?: string;
  detail?: string;
  depth?: number;
  group?: string;
};

export function matchingOptions(options: Option[], query: string): Option[] {
  const wanted = query.trim().toLowerCase();
  return wanted === ''
    ? options
    : options.filter((option) => `${option.path ?? option.label} ${option.detail ?? ''}`.toLowerCase().includes(wanted));
}

export function findByPrefix(options: Option[], text: string): number {
  return options.findIndex((option) => option.label.toLowerCase().startsWith(text.toLowerCase()));
}
