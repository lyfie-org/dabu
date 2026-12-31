import { useId, useState, type KeyboardEvent } from 'react';
import { flushSync } from 'react-dom';
import { CalendarBlank, CaretLeft, CaretRight } from '@phosphor-icons/react';
import { useAppData } from '../AppData';
import { addDays, addMonths, describeDay, firstWeekday, monthWeeks, startOfWeek } from '../calendar';
import { formatDate, today } from '../dates';
import { usePopover } from '../hooks/usePopover';
import { FieldShell, type FieldText } from './FieldShell';

type DateFieldProps = FieldText & {
  name?: string;
  value?: string;
  defaultValue?: string;
  emptyLabel?: string;
  onChange?: (value: string) => void;
};

export function DateField({ label, help, hint, className, name, value, defaultValue, emptyLabel, onChange }: DateFieldProps) {
  const id = useId();
  const { settings, locale } = useAppData();
  const [ownValue, setOwnValue] = useState(defaultValue ?? '');
  const { anchor, panel, open, rendered, show, hide, onToggle, notePress, takePress } = usePopover<HTMLButtonElement>();
  const current = value ?? ownValue;

  function openCalendar() {
    show();
    panel.current?.querySelector<HTMLElement>('[data-cursor="true"]')?.focus({ preventScroll: true });
  }

  function pick(day: string) {
    setOwnValue(day);
    onChange?.(day);
    close();
  }

  function close() {
    hide();
    anchor.current?.focus({ preventScroll: true });
  }

  function onKeyDown(event: KeyboardEvent) {
    if (event.key === 'Escape' && open) {
      event.preventDefault();
      event.stopPropagation();
      close();
    }
  }

  return (
    <FieldShell id={id} label={label} help={help} hint={hint} className={className}>
      {name && <input type="hidden" name={name} value={current} />}
      <button
        ref={anchor}
        id={id}
        className="select"
        type="button"
        aria-haspopup="dialog"
        aria-expanded={open}
        aria-describedby={`${id}-value`}
        onPointerDown={notePress}
        onClick={() => (takePress() ? hide() : openCalendar())}
        onKeyDown={(event) => {
          onKeyDown(event);
          if (event.key === 'ArrowDown' && !open) {
            event.preventDefault();
            openCalendar();
          }
        }}
      >
        <span id={`${id}-value`} className={current ? 'select-value' : 'select-value select-empty'}>
          {current ? formatDate(current, settings.dateFormat, locale) : emptyLabel}
        </span>
        <CalendarBlank size={16} aria-hidden="true" />
      </button>
      <div
        ref={panel}
        className="popover calendar-panel"
        popover="auto"
        role="dialog"
        aria-label={label}
        onToggle={onToggle}
        onKeyDown={onKeyDown}
      >
        {rendered && <Calendar value={current} clearable={emptyLabel !== undefined} onPick={pick} />}
      </div>
    </FieldShell>
  );
}

type CalendarProps = {
  value: string;
  clearable: boolean;
  onPick: (day: string) => void;
};

function Calendar({ value, clearable, onPick }: CalendarProps) {
  const { settings, locale } = useAppData();
  const [cursor, setCursor] = useState(value || today());
  const [choosingMonth, setChoosingMonth] = useState(false);
  const weekStart = firstWeekday(settings.weekStart, locale);
  const weeks = monthWeeks(cursor, weekStart);
  const month = cursor.slice(0, 7);
  const year = cursor.slice(0, 4);
  const step = choosingMonth ? 12 : 1;

  function moveTo(day: string, grid: HTMLElement) {
    flushSync(() => setCursor(day));
    grid.querySelector<HTMLElement>('[data-cursor="true"]')?.focus();
  }

  function onGridKeyDown(event: KeyboardEvent<HTMLElement>) {
    const moves: Record<string, () => string> = {
      ArrowLeft: () => addDays(cursor, -1),
      ArrowRight: () => addDays(cursor, 1),
      ArrowUp: () => addDays(cursor, -7),
      ArrowDown: () => addDays(cursor, 7),
      Home: () => startOfWeek(cursor, weekStart),
      End: () => addDays(startOfWeek(cursor, weekStart), 6),
      PageUp: () => addMonths(cursor, event.shiftKey ? -12 : -1),
      PageDown: () => addMonths(cursor, event.shiftKey ? 12 : 1),
    };
    const move = moves[event.key];
    if (move) {
      event.preventDefault();
      moveTo(move(), event.currentTarget);
    }
  }

  return (
    <div className="calendar">
      <div className="calendar-head">
        <button
          className="calendar-title"
          type="button"
          aria-expanded={choosingMonth}
          onClick={() => setChoosingMonth((choosing) => !choosing)}
        >
          {choosingMonth ? year : describeDay(cursor, locale, { month: 'long', year: 'numeric' })}
          <CaretRight size={12} weight="bold" aria-hidden="true" />
        </button>
        <button
          className="icon-button"
          type="button"
          aria-label={choosingMonth ? 'Previous year' : 'Previous month'}
          onClick={() => setCursor(addMonths(cursor, -step))}
        >
          <CaretLeft size={18} />
        </button>
        <button
          className="icon-button"
          type="button"
          aria-label={choosingMonth ? 'Next year' : 'Next month'}
          onClick={() => setCursor(addMonths(cursor, step))}
        >
          <CaretRight size={18} />
        </button>
      </div>

      {choosingMonth ? (
        <div className="calendar-months">
          {Array.from({ length: 12 }, (_, index) => `${year}-${String(index + 1).padStart(2, '0')}`).map((choice) => (
            <button
              key={choice}
              className="calendar-month"
              type="button"
              aria-pressed={choice === month}
              onClick={() => {
                setCursor(`${choice}-01`);
                setChoosingMonth(false);
              }}
            >
              {describeDay(`${choice}-01`, locale, { month: 'short' })}
            </button>
          ))}
        </div>
      ) : (
        <div className="calendar-grid" role="grid" onKeyDown={onGridKeyDown}>
          <div className="calendar-week" role="row">
            {weeks[0].map((day) => (
              <span key={day} className="calendar-weekday" role="columnheader" aria-label={describeDay(day, locale, { weekday: 'long' })}>
                {describeDay(day, locale, { weekday: 'narrow' })}
              </span>
            ))}
          </div>
          {weeks.map((week) => (
            <div key={week[0]} className="calendar-week" role="row">
              {week.map((day) => (
                <span key={day} role="gridcell" aria-selected={day === value}>
                  <button
                    className="calendar-day"
                    type="button"
                    tabIndex={day === cursor ? 0 : -1}
                    data-cursor={day === cursor}
                    data-outside={day.slice(0, 7) !== month}
                    aria-current={day === today() ? 'date' : undefined}
                    aria-label={describeDay(day, locale, { dateStyle: 'full' })}
                    onClick={() => onPick(day)}
                  >
                    {Number(day.slice(8))}
                  </button>
                </span>
              ))}
            </div>
          ))}
        </div>
      )}

      <div className="calendar-foot">
        {clearable && value !== '' && (
          <button className="text-button" type="button" onClick={() => onPick('')}>
            Clear
          </button>
        )}
        <button className="text-button" type="button" onClick={() => onPick(today())}>
          Today
        </button>
      </div>
    </div>
  );
}
