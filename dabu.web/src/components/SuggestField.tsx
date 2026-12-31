import { useId, useState, type KeyboardEvent } from 'react';
import { usePopover } from '../hooks/usePopover';
import { FieldShell, type FieldText } from './FieldShell';

type SuggestFieldProps = FieldText & {
  value: string;
  suggestions: string[];
  maxLength: number;
  onChange: (value: string) => void;
};

const mostShown = 6;

export function SuggestField({ label, help, hint, className, value, suggestions, maxLength, onChange }: SuggestFieldProps) {
  const id = useId();
  const listId = `${id}-suggestions`;
  const [active, setActive] = useState(-1);
  const { anchor, panel, open, rendered, show, hide, place, onToggle } = usePopover<HTMLInputElement>();
  const matches = matching(value);

  function matching(text: string) {
    const wanted = text.trim().toLowerCase();
    return suggestions
      .filter((suggestion) => suggestion.toLowerCase().includes(wanted) && suggestion.toLowerCase() !== wanted)
      .slice(0, mostShown);
  }

  function type(text: string) {
    onChange(text);
    setActive(-1);
    if (text.trim() !== '' && matching(text).length > 0) {
      show();
      requestAnimationFrame(place);
    } else {
      hide();
    }
  }

  function pick(suggestion: string) {
    onChange(suggestion);
    hide();
  }

  function onKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (!open) {
      if (event.key === 'ArrowDown' && matches.length > 0) {
        event.preventDefault();
        setActive(0);
        show();
      }
      return;
    }
    switch (event.key) {
      case 'ArrowDown':
        setActive(Math.min(active + 1, matches.length - 1));
        break;
      case 'ArrowUp':
        setActive(Math.max(active - 1, -1));
        break;
      case 'Escape':
        event.stopPropagation();
        hide();
        break;
      case 'Enter':
        if (active < 0) {
          hide();
          return;
        }
        pick(matches[active]);
        break;
      default:
        return;
    }
    event.preventDefault();
  }

  return (
    <FieldShell id={id} label={label} help={help} hint={hint} className={className}>
      <input
        ref={anchor}
        id={id}
        className="input"
        role="combobox"
        aria-autocomplete="list"
        aria-expanded={open}
        aria-controls={listId}
        aria-activedescendant={open && active >= 0 ? `${listId}-${active}` : undefined}
        autoComplete="off"
        value={value}
        maxLength={maxLength}
        onChange={(event) => type(event.target.value)}
        onKeyDown={onKeyDown}
        onBlur={hide}
      />
      <div ref={panel} className="popover suggest-panel" popover="manual" onToggle={onToggle}>
        {rendered && (
          <div id={listId} className="option-list" role="listbox" aria-label={label}>
            {matches.map((suggestion, index) => (
              <div
                key={suggestion}
                id={`${listId}-${index}`}
                className="option"
                role="option"
                aria-selected={index === active}
                data-active={index === active}
                onPointerDown={(event) => event.preventDefault()}
                onPointerMove={() => setActive(index)}
                onClick={() => pick(suggestion)}
              >
                {suggestion}
              </div>
            ))}
          </div>
        )}
      </div>
    </FieldShell>
  );
}
