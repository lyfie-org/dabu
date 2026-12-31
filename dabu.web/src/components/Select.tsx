import { useEffect, useId, useRef, useState, type KeyboardEvent } from 'react';
import { CaretUpDown, Check, MagnifyingGlass } from '@phosphor-icons/react';
import { usePopover } from '../hooks/usePopover';
import { findByPrefix, matchingOptions, type Option } from './options';

export type SelectProps = {
  id?: string;
  name?: string;
  label: string;
  options: Option[];
  value?: string;
  defaultValue?: string;
  onChange?: (value: string) => void;
  size?: 'regular' | 'small';
};

const searchableFrom = 11;
const typingPause = 700;

export function Select({ id, name, label, options, value, defaultValue, onChange, size = 'regular' }: SelectProps) {
  const listId = useId();
  const [ownValue, setOwnValue] = useState(defaultValue ?? options[0]?.value ?? '');
  const [active, setActive] = useState(0);
  const [query, setQuery] = useState('');
  const typed = useRef({ text: '', at: 0 });
  const { anchor, panel, open, rendered, show, hide, place, onToggle, notePress, takePress } = usePopover<HTMLButtonElement>();

  const current = value ?? ownValue;
  const chosen = options.find((option) => option.value === current);
  const searchable = options.length >= searchableFrom;
  const shown = matchingOptions(options, query);
  const activeId = open && shown[active] ? `${listId}-${active}` : undefined;

  useEffect(() => {
    if (open) {
      panel.current?.querySelector('[data-active="true"]')?.scrollIntoView({ block: 'nearest' });
    }
  }, [open, active, panel]);

  function openList() {
    setQuery('');
    setActive(
      Math.max(
        options.findIndex((option) => option.value === current),
        0,
      ),
    );
    show();
    panel.current?.querySelector('[data-active="true"]')?.scrollIntoView({ block: 'nearest' });
    if (searchable && window.matchMedia('(pointer: fine)').matches) {
      panel.current?.querySelector('input')?.focus({ preventScroll: true });
    }
  }

  function pick(option: Option | undefined) {
    if (option) {
      setOwnValue(option.value);
      if (option.value !== current) {
        onChange?.(option.value);
      }
    }
    hide();
    anchor.current?.focus({ preventScroll: true });
  }

  function search(text: string) {
    setQuery(text);
    setActive(0);
    requestAnimationFrame(place);
  }

  function jumpTo(letter: string) {
    const now = Date.now();
    const text = now - typed.current.at > typingPause ? letter : typed.current.text + letter;
    typed.current = { text, at: now };
    const index = findByPrefix(shown, text);
    if (index >= 0) {
      setActive(index);
    }
  }

  function onKeyDown(event: KeyboardEvent<HTMLElement>) {
    if (event.ctrlKey || event.metaKey || event.altKey) {
      return;
    }
    if (!open) {
      if (['ArrowDown', 'ArrowUp', 'Enter', ' '].includes(event.key)) {
        event.preventDefault();
        openList();
      }
      return;
    }

    const last = shown.length - 1;
    const inSearch = event.target instanceof HTMLInputElement;
    switch (event.key) {
      case 'ArrowDown':
        setActive(Math.min(active + 1, last));
        break;
      case 'ArrowUp':
        setActive(Math.max(active - 1, 0));
        break;
      case 'Home':
        setActive(0);
        break;
      case 'End':
        setActive(last);
        break;
      case 'Enter':
        pick(shown[active]);
        break;
      case 'Escape':
        event.stopPropagation();
        pick(undefined);
        break;
      case 'Tab':
        pick(shown[active]);
        return;
      default:
        if (inSearch || event.key.length !== 1) {
          return;
        }
        if (event.key === ' ') {
          pick(shown[active]);
        } else {
          jumpTo(event.key);
        }
    }
    event.preventDefault();
  }

  return (
    <>
      {name && <input type="hidden" name={name} value={current} />}
      <button
        ref={anchor}
        id={id}
        className={size === 'small' ? 'select select-small' : 'select'}
        type="button"
        role="combobox"
        aria-label={id ? undefined : label}
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-controls={listId}
        aria-activedescendant={activeId}
        onPointerDown={notePress}
        onClick={() => (takePress() ? hide() : openList())}
        onKeyDown={onKeyDown}
      >
        <span className="select-value">{chosen?.label}</span>
        <CaretUpDown size={14} aria-hidden="true" />
      </button>
      <div ref={panel} className="popover select-panel" popover="auto" onToggle={onToggle}>
        {rendered && (
          <>
            <p className="popover-title" aria-hidden="true">
              {label}
            </p>
            {searchable && (
              <div className="select-search">
                <MagnifyingGlass size={16} aria-hidden="true" />
                <input
                  type="text"
                  role="combobox"
                  aria-label={`Search ${label.toLowerCase()}`}
                  aria-expanded="true"
                  aria-controls={listId}
                  aria-activedescendant={activeId}
                  placeholder="Search"
                  autoComplete="off"
                  value={query}
                  onChange={(event) => search(event.target.value)}
                  onKeyDown={onKeyDown}
                />
              </div>
            )}
            <div id={listId} className="option-list" role="listbox" aria-label={label}>
              {shown.map((option, index) => (
                <OptionRow
                  key={option.value}
                  id={`${listId}-${index}`}
                  option={option}
                  heading={option.group !== shown[index - 1]?.group ? option.group : undefined}
                  flat={query !== ''}
                  active={index === active}
                  selected={option.value === current}
                  onPoint={() => setActive(index)}
                  onPick={() => pick(option)}
                />
              ))}
              {shown.length === 0 && <p className="option-none">No match</p>}
            </div>
          </>
        )}
      </div>
    </>
  );
}

type OptionRowProps = {
  id: string;
  option: Option;
  heading: string | undefined;
  flat: boolean;
  active: boolean;
  selected: boolean;
  onPoint: () => void;
  onPick: () => void;
};

function OptionRow({ id, option, heading, flat, active, selected, onPoint, onPick }: OptionRowProps) {
  return (
    <>
      {heading && (
        <p className="option-heading" role="presentation">
          {heading}
        </p>
      )}
      <div
        id={id}
        className="option"
        role="option"
        aria-selected={selected}
        data-active={active}
        style={{ paddingInlineStart: flat ? undefined : `${12 + (option.depth ?? 0) * 18}px` }}
        onPointerMove={active ? undefined : onPoint}
        onClick={onPick}
      >
        <span>{flat ? (option.path ?? option.label) : option.label}</span>
        {option.detail && <small>{option.detail}</small>}
        {selected && <Check size={16} weight="bold" aria-hidden="true" />}
      </div>
    </>
  );
}
