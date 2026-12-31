import { useCallback, useEffect, useRef, useState, type ToggleEvent } from 'react';
import { flushSync } from 'react-dom';

const gap = 6;
const screenMargin = 12;

export function usePopover<Anchor extends HTMLElement>() {
  const anchor = useRef<Anchor>(null);
  const panel = useRef<HTMLDivElement>(null);
  const showing = useRef(false);
  const pressedWhileOpen = useRef(false);
  const [open, setOpen] = useState(false);
  const [rendered, setRendered] = useState(false);

  const place = useCallback(() => {
    if (!anchor.current || !panel.current) {
      return;
    }
    const box = anchor.current.getBoundingClientRect();
    const style = panel.current.style;
    const below = window.innerHeight - box.bottom - gap - screenMargin;
    const above = box.top - gap - screenMargin;
    style.setProperty('--room', `${Math.max(below, above)}px`);
    style.setProperty('--anchor-width', `${box.width}px`);

    const { offsetHeight: height, offsetWidth: width } = panel.current;
    const opensUp = height > below && above > below;
    const left = Math.max(screenMargin, Math.min(box.left, window.innerWidth - width - screenMargin));
    style.setProperty('--x', `${left}px`);
    style.setProperty('--y', `${opensUp ? box.top - gap - height : box.bottom + gap}px`);
    style.setProperty('--origin-x', `${box.left + Math.min(box.width / 2, 32) - left}px`);
    panel.current.dataset.side = opensUp ? 'top' : 'bottom';
  }, []);

  useEffect(() => {
    if (!open) {
      return;
    }
    window.addEventListener('resize', place);
    window.addEventListener('scroll', place, true);
    return () => {
      window.removeEventListener('resize', place);
      window.removeEventListener('scroll', place, true);
    };
  }, [open, place]);

  function show() {
    if (showing.current) {
      return;
    }
    showing.current = true;
    flushSync(() => {
      setRendered(true);
      setOpen(true);
    });
    panel.current?.showPopover();
    place();
  }

  function hide() {
    if (showing.current) {
      panel.current?.hidePopover();
    }
  }

  async function onToggle(event: ToggleEvent<HTMLDivElement>) {
    showing.current = event.newState === 'open';
    setOpen(showing.current);
    if (!showing.current) {
      await Promise.allSettled(event.currentTarget.getAnimations().map((animation) => animation.finished));
      setRendered(showing.current);
    }
  }

  function notePress() {
    pressedWhileOpen.current = showing.current;
  }

  function takePress() {
    const wasOpen = pressedWhileOpen.current;
    pressedWhileOpen.current = false;
    return wasOpen;
  }

  return { anchor, panel, open, rendered, show, hide, place, onToggle, notePress, takePress };
}
