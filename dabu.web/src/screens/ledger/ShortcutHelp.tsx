import { Sheet } from '../../components/Sheet';

const shortcuts = [
  ['n', 'New transaction'],
  ['/', 'Search'],
  ['j', 'Next'],
  ['k', 'Previous'],
  ['e', 'Edit'],
  ['d', 'Duplicate'],
  ['x', 'Delete'],
  ['?', 'Show this list'],
];

export function ShortcutHelp({ onClosed }: { onClosed: () => void }) {
  return (
    <Sheet title="Keyboard shortcuts" onClosed={onClosed} closeOnBackdrop>
      {() => (
        <dl className="shortcuts">
          {shortcuts.map(([keys, action]) => (
            <div key={keys}>
              <dt>{action}</dt>
              <dd>
                <kbd>{keys}</kbd>
              </dd>
            </div>
          ))}
        </dl>
      )}
    </Sheet>
  );
}
