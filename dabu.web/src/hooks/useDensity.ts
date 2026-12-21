import { useEffect, useState } from 'react';

export type Density = 'comfortable' | 'compact';

const storageKey = 'dabu.density';

export function useDensity() {
  const [density, setDensity] = useState<Density>(() => (localStorage.getItem(storageKey) === 'compact' ? 'compact' : 'comfortable'));

  useEffect(() => {
    document.documentElement.dataset.density = density;
    localStorage.setItem(storageKey, density);
  }, [density]);

  return { density, toggleDensity: () => setDensity((current) => (current === 'compact' ? 'comfortable' : 'compact')) };
}
