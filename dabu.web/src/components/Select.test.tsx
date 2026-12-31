import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { SelectField } from './SelectField';

const months = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
].map((label, index) => ({ value: String(index + 1), label }));

describe('select', () => {
  afterEach(cleanup);

  it('opens on click, marks the current choice and reports a new one', async () => {
    const onChange = vi.fn();
    render(<SelectField label="Month" options={months.slice(0, 4)} value="2" onChange={onChange} />);

    await userEvent.click(screen.getByRole('combobox', { name: 'Month' }));
    expect(screen.getByRole('option', { selected: true }).textContent).toBe('February');
    await userEvent.click(screen.getByRole('option', { name: 'April' }));

    expect(onChange).toHaveBeenCalledExactlyOnceWith('4');
  });

  it('works from the keyboard and leaves the choice alone on Escape', async () => {
    const onChange = vi.fn();
    render(<SelectField label="Month" options={months.slice(0, 4)} value="1" onChange={onChange} />);

    await userEvent.tab();
    await userEvent.keyboard('{Enter}{ArrowDown}{Escape}');
    expect(onChange).not.toHaveBeenCalled();
    await userEvent.keyboard('{Enter}m{Enter}');

    expect(onChange).toHaveBeenCalledExactlyOnceWith('3');
    expect(document.activeElement).toBe(screen.getByRole('combobox', { name: 'Month' }));
  });

  it('offers a search once the list is long', async () => {
    render(<SelectField label="Month" options={months} />);

    await userEvent.click(screen.getByRole('combobox', { name: 'Month' }));
    await userEvent.type(screen.getByPlaceholderText('Search'), 'ber');

    expect(screen.getAllByRole('option').map((option) => option.textContent)).toEqual(['September', 'October', 'November', 'December']);
  });

  it('submits its value with the form', async () => {
    const { container } = render(
      <form>
        <SelectField label="Month" name="month" options={months.slice(0, 4)} />
      </form>,
    );

    await userEvent.click(screen.getByRole('combobox', { name: 'Month' }));
    await userEvent.click(screen.getByRole('option', { name: 'March' }));

    expect(new FormData(container.querySelector('form') as HTMLFormElement).get('month')).toBe('3');
  });
});
