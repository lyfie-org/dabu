import type { StatementFormat } from '../../api';

const standardNames: Record<Exclude<StatementFormat['file'], 'table' | 'pdf' | 'alert'>, string> = {
  ofx: 'OFX and QFX',
  qif: 'QIF',
  camt053: 'CAMT.053',
  mt940: 'MT940',
};

export function KnownFormats({ formats }: { formats: StatementFormat[] }) {
  const layouts = formats.filter((format) => format.file === 'table' || format.file === 'pdf');
  const standards = formats.flatMap((format) =>
    format.file === 'table' || format.file === 'pdf' || format.file === 'alert' ? [] : [standardNames[format.file]],
  );
  return (
    <details className="known-formats">
      <summary>Layouts Dabu recognises</summary>
      <p className="faint">
        Files in {standards.join(', ')} are read as they are. These bank exports are recognised by their columns; any other PDF, CSV or
        Excel file works too once you say what each column holds.
      </p>
      <ul>
        {layouts.map((format) => (
          <li key={format.id}>
            {format.name}
            {format.country && <span className="faint"> · {format.country}</span>}
          </li>
        ))}
      </ul>
    </details>
  );
}
