const shortcuts = [
  ['n', 'New entry'],
  ['/', 'Search all entries'],
  ['j / ↓', 'Next entry'],
  ['k / ↑', 'Previous entry'],
  ['e or Enter', 'Edit the selected entry'],
  ['d', 'Duplicate the selected entry with today’s date'],
  ['x or Delete', 'Delete the selected entry (you can undo)'],
  ['Esc', 'Close the editor or this list'],
  ['?', 'Show or hide these shortcuts'],
];

export function ShortcutHelp({ onClose }: { onClose: () => void }) {
  return (
    <section className="shortcut-help" aria-labelledby="shortcut-heading">
      <div className="panel-row">
        <h2 id="shortcut-heading">Keyboard shortcuts</h2>
        <button className="button button-quiet" type="button" onClick={onClose}>
          Close
        </button>
      </div>
      <dl>
        {shortcuts.map(([keys, action]) => (
          <div key={keys}>
            <dt>
              <kbd>{keys}</kbd>
            </dt>
            <dd>{action}</dd>
          </div>
        ))}
      </dl>
    </section>
  );
}
