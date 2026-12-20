import { useMemo } from 'react';
import qrcode from 'qrcode-generator';

type QrCodeProps = {
  text: string;
  size: number;
  label: string;
};

const quietZone = 4;

export function QrCode({ text, size, label }: QrCodeProps) {
  const { count, modules } = useMemo(() => {
    const code = qrcode(0, 'M');
    code.addData(text);
    code.make();
    const moduleCount = code.getModuleCount();
    const dark: [number, number][] = [];
    for (let row = 0; row < moduleCount; row++) {
      for (let column = 0; column < moduleCount; column++) {
        if (code.isDark(row, column)) {
          dark.push([column, row]);
        }
      }
    }
    return { count: moduleCount, modules: dark };
  }, [text]);

  const extent = count + quietZone * 2;

  return (
    <svg
      className="qr-code"
      viewBox={`${-quietZone} ${-quietZone} ${extent} ${extent}`}
      width={size}
      height={size}
      role="img"
      aria-label={label}
      shapeRendering="crispEdges"
    >
      <rect className="qr-code-paper" x={-quietZone} y={-quietZone} width={extent} height={extent} />
      <g className="qr-code-ink">
        {modules.map(([x, y]) => (
          <rect key={`${x}-${y}`} x={x} y={y} width={1} height={1} />
        ))}
      </g>
    </svg>
  );
}
