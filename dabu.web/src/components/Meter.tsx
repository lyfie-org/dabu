type MeterProps = {
  share: number;
  over: boolean;
};

export function Meter({ share, over }: MeterProps) {
  return (
    <span className={over ? 'meter meter-over' : 'meter'} aria-hidden="true">
      <span style={{ width: `${share * 100}%` }} />
    </span>
  );
}
