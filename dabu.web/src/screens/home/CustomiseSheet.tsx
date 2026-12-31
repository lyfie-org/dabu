import { ArrowDown, ArrowUp } from '@phosphor-icons/react';
import type { HomeCard } from '../../api';
import { ErrorText } from '../../components/ErrorText';
import { Sheet } from '../../components/Sheet';
import { Switch } from '../../components/Switch';
import { everyCard, homeCards, movedBy } from './homeCards';

type CustomiseSheetProps = {
  cards: HomeCard[];
  error: string | undefined;
  onChange: (cards: HomeCard[]) => void;
  onClosed: () => void;
};

export function CustomiseSheet({ cards, error, onChange, onClosed }: CustomiseSheetProps) {
  const unpinned = everyCard.filter((card) => !cards.includes(card));

  return (
    <Sheet title="Your overview" onClosed={onClosed} closeOnBackdrop>
      {() => (
        <>
          <ul className="rows customise">
            {[...cards, ...unpinned].map((card) => {
              const { label, detail } = homeCards[card];
              const position = cards.indexOf(card);
              const pinned = position >= 0;
              return (
                <li key={card} className="row">
                  <span className="row-text">
                    <Switch
                      label={label}
                      checked={pinned}
                      onChange={(checked) => onChange(checked ? [...cards, card] : cards.filter((other) => other !== card))}
                    />
                    {detail && <small>{detail}</small>}
                  </span>
                  <span className="row-actions">
                    <button
                      className="icon-button"
                      type="button"
                      aria-label={`Move ${label} up`}
                      disabled={!pinned || position === 0}
                      onClick={() => onChange(movedBy(cards, card, -1))}
                    >
                      <ArrowUp size={18} />
                    </button>
                    <button
                      className="icon-button"
                      type="button"
                      aria-label={`Move ${label} down`}
                      disabled={!pinned || position === cards.length - 1}
                      onClick={() => onChange(movedBy(cards, card, 1))}
                    >
                      <ArrowDown size={18} />
                    </button>
                  </span>
                </li>
              );
            })}
          </ul>
          <ErrorText>{error}</ErrorText>
        </>
      )}
    </Sheet>
  );
}
