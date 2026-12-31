import { useRef, type PointerEvent } from 'react';

const deceleration = 0.998;
const stretch = 0.55;

function resist(overshoot: number, height: number) {
  return (overshoot * height * stretch) / (height + stretch * Math.abs(overshoot));
}

export function useDragToDismiss(dismiss: () => void) {
  const drag = useRef({ startY: 0, lastY: 0, lastAt: 0, velocity: 0 });

  function onPointerDown(event: PointerEvent<HTMLElement>) {
    const sheet = event.currentTarget.closest('dialog');
    const onButton = event.target instanceof Element && event.target.closest('button');
    if (!sheet || onButton || !window.matchMedia('(max-width: 640px)').matches) {
      return;
    }
    event.currentTarget.setPointerCapture(event.pointerId);
    drag.current = { startY: event.clientY, lastY: event.clientY, lastAt: event.timeStamp, velocity: 0 };
    sheet.dataset.dragging = 'true';
  }

  function onPointerMove(event: PointerEvent<HTMLElement>) {
    const sheet = event.currentTarget.closest('dialog');
    if (!sheet?.dataset.dragging) {
      return;
    }
    const { startY, lastY, lastAt } = drag.current;
    const elapsed = Math.max(event.timeStamp - lastAt, 1);
    drag.current = { startY, lastY: event.clientY, lastAt: event.timeStamp, velocity: (event.clientY - lastY) / elapsed };
    const distance = event.clientY - startY;
    sheet.style.translate = `0 ${distance < 0 ? resist(distance, sheet.offsetHeight) : distance}px`;
  }

  function onPointerUp(event: PointerEvent<HTMLElement>) {
    const sheet = event.currentTarget.closest('dialog');
    if (!sheet?.dataset.dragging) {
      return;
    }
    const { startY, lastY, velocity } = drag.current;
    const landing = lastY - startY + (velocity * deceleration) / (1 - deceleration);
    delete sheet.dataset.dragging;
    sheet.style.translate = '';
    if (landing > sheet.offsetHeight / 2) {
      dismiss();
    }
  }

  return { onPointerDown, onPointerMove, onPointerUp, onPointerCancel: onPointerUp };
}
