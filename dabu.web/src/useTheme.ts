import { useEffect, useState } from 'react';

export type Theme = 'light' | 'dark';

const storageKey = 'dabu.theme';

function initialTheme(): Theme {
  const stored = localStorage.getItem(storageKey);
  if (stored === 'light' || stored === 'dark') {
    return stored;
  }

  return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
}

export function useTheme() {
  const [theme, setTheme] = useState<Theme>(initialTheme);

  useEffect(() => {
    document.documentElement.dataset.theme = theme;
  }, [theme]);

  function toggleTheme() {
    const next = theme === 'light' ? 'dark' : 'light';
    localStorage.setItem(storageKey, next);
    setTheme(next);
  }

  return { theme, toggleTheme };
}
