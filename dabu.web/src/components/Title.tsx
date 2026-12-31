import type { ReactNode } from 'react';
import { HelpTip } from './HelpTip';

type TitleProps = {
  id?: string;
  level?: 1 | 2;
  help: ReactNode;
  children: string;
};

export function Title({ id, level = 2, help, children }: TitleProps) {
  const Heading = level === 1 ? 'h1' : 'h2';

  return (
    <div className="title">
      <Heading id={id} className={level === 2 ? 'section-title' : undefined}>
        {children}
      </Heading>
      <HelpTip about={children.toLowerCase()}>{help}</HelpTip>
    </div>
  );
}
