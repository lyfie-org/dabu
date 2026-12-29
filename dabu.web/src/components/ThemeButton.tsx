import { Moon, Sun } from '@phosphor-icons/react';
import type { Theme } from '../useTheme';

type ThemeButtonProps = {
  theme: Theme;
  onToggle: () => void;
};

export function ThemeButton({ theme, onToggle }: ThemeButtonProps) {
  const label = theme === 'light' ? 'Dark theme' : 'Light theme';
  return (
    <button className="icon-button" type="button" onClick={onToggle} aria-label={label} title={label}>
      {theme === 'light' ? <Moon /> : <Sun />}
    </button>
  );
}
