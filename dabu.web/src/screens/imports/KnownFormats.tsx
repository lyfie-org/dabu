import type { StatementFormat } from '../../api';
import { Disclosure } from '../../components/Disclosure';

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
    <Disclosure summary="Which banks work?">
      <p>
        These are recognised right away, along with {standards.join(', ')}. For any other bank, you tell Dabu once what each column means.
      </p>
      <ul className="format-list">
        {layouts.map((format) => (
          <li key={format.id}>{format.name}</li>
        ))}
      </ul>
    </Disclosure>
  );
}
