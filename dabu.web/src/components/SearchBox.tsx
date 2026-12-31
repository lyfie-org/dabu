import { useRef, type FormEvent } from 'react';
import { useNavigate, useSearchParams } from 'react-router';
import { MagnifyingGlass } from '@phosphor-icons/react';
import { useShortcuts } from '../hooks/useShortcuts';

export function SearchBox() {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const searchBox = useRef<HTMLInputElement>(null);

  useShortcuts({ '/': () => searchBox.current?.focus() });

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const text = String(new FormData(event.currentTarget).get('q')).trim();
    if (text) {
      navigate(`/search?q=${encodeURIComponent(text)}`);
    }
  }

  return (
    <form className="search-box" role="search" onSubmit={search}>
      <MagnifyingGlass aria-hidden="true" />
      <input
        ref={searchBox}
        name="q"
        type="search"
        aria-label="Search transactions"
        placeholder="Search transactions"
        defaultValue={searchParams.get('q') ?? ''}
      />
      <kbd aria-hidden="true">/</kbd>
    </form>
  );
}
