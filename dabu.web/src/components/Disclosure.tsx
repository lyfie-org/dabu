import type { ReactNode } from 'react';
import { CaretRight } from '@phosphor-icons/react';

type DisclosureProps = {
  summary: string;
  startsOpen?: boolean;
  children: ReactNode;
};

export function Disclosure({ summary, startsOpen, children }: DisclosureProps) {
  return (
    <details className="disclosure" open={startsOpen}>
      <summary>
        <CaretRight size={14} weight="bold" aria-hidden="true" />
        {summary}
      </summary>
      <div className="disclosure-body">{children}</div>
    </details>
  );
}
