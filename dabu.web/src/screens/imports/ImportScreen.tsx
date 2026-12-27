import { useEffect, useState, type FormEvent } from 'react';
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router';
import {
  api,
  PasswordRequiredError,
  type Account,
  type ImportDetail,
  type ImportProfile,
  type StatementFormat,
  type UploadedFile,
} from '../../api';
import { useAppData } from '../../AppData';
import { formatDate } from '../../dates';
import { formatAmount } from '../../money';
import { KnownFormats } from './KnownFormats';
import { MappingForm } from './MappingForm';
import { RecognisedImport } from './RecognisedImport';
import { blankMapping, fitsColumns, type MappingDraft } from './columnRoles';

type Stage =
  | { step: 'choose' }
  | { step: 'recognised'; file: UploadedFile; format: StatementFormat; account: Account; password: string | null }
  | { step: 'map'; file: UploadedFile; account: Account; initial: MappingDraft; profiles: ImportProfile[]; password: string | null };

const acceptedFiles = [
  '.csv',
  '.pdf',
  '.tsv',
  '.txt',
  '.xlsx',
  '.ofx',
  '.qfx',
  '.qif',
  '.xml',
  '.sta',
  '.940',
  'text/csv',
  'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
].join(',');

async function startingMapping(accountId: string, file: UploadedFile): Promise<MappingDraft> {
  if (file.recognised) {
    return file.guess ?? blankMapping();
  }
  const previous = (await api.imports(accountId)).find((batch) => batch.mapping !== null && fitsColumns(batch.mapping, file.columnCount));
  return previous?.mapping ?? file.guess ?? blankMapping();
}

export function ImportScreen() {
  const [searchParams] = useSearchParams();
  const batchId = searchParams.get('batch');
  return batchId ? <ImportResult key={batchId} batchId={batchId} /> : <ImportFlow />;
}

function ImportFlow() {
  const { accounts } = useAppData();
  const [searchParams] = useSearchParams();
  const location = useLocation();
  const navigate = useNavigate();
  const openAccounts = accounts.filter((account) => !account.closed);
  const [accountId, setAccountId] = useState(searchParams.get('account') ?? openAccounts[0]?.id ?? '');
  const [stage, setStage] = useState<Stage>({ step: 'choose' });
  const [error, setError] = useState<string | undefined>((location.state as { notice?: string } | null)?.notice);
  const [busy, setBusy] = useState(false);
  const [formats, setFormats] = useState<StatementFormat[]>([]);
  const [needsPassword, setNeedsPassword] = useState(false);

  useEffect(() => {
    api
      .formats()
      .then(setFormats)
      .catch(() => setFormats([]));
  }, []);

  async function chooseColumns(file: UploadedFile, account: Account, password: string | null) {
    const [initial, profiles] = await Promise.all([startingMapping(account.id, file), api.importProfiles()]);
    setStage({ step: 'map', file, account, initial, profiles, password });
  }

  async function read(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const file = form.get('file');
    const password = String(form.get('password') ?? '') || null;
    const account = openAccounts.find((candidate) => candidate.id === accountId);
    if (!account) {
      setError('Choose the account the statement belongs to.');
      return;
    }
    if (!(file instanceof File) || file.size === 0) {
      setError('Choose a statement file.');
      return;
    }
    setBusy(true);
    try {
      const uploaded = await api.uploadFile(file, password);
      setError(undefined);
      if (uploaded.recognised) {
        setStage({ step: 'recognised', file: uploaded, format: uploaded.recognised, account, password });
      } else {
        await chooseColumns(uploaded, account, password);
      }
    } catch (failure) {
      if (failure instanceof PasswordRequiredError) {
        setNeedsPassword(true);
      }
      setError(failure instanceof Error ? failure.message : String(failure));
    } finally {
      setBusy(false);
    }
  }

  if (openAccounts.length === 0) {
    return (
      <>
        <h1>Import a statement</h1>
        <p className="lead">
          Add an <Link to="/accounts">account</Link> first, then import its statement.
        </p>
      </>
    );
  }

  return (
    <>
      <h1>Import a statement</h1>
      {stage.step === 'choose' && (
        <form className="settings-section form settings-form" onSubmit={read} aria-label="Choose a statement">
          <p className="lead">
            Download the statement from your bank as PDF, CSV, Excel, OFX, QIF, CAMT.053 or MT940. Dabu keeps the original file, so you can
            always see where an entry came from.
          </p>
          <label className="entry-field">
            <span>Account</span>
            <select value={accountId} onChange={(event) => setAccountId(event.target.value)}>
              {openAccounts.map((account) => (
                <option key={account.id} value={account.id}>
                  {account.name}
                </option>
              ))}
            </select>
          </label>
          <label className="entry-field">
            <span>Statement file</span>
            <input name="file" type="file" accept={acceptedFiles} />
          </label>
          {needsPassword && (
            <label className="entry-field">
              <span>PDF password</span>
              <input name="password" type="password" autoComplete="off" autoFocus />
              <small className="faint">Dabu uses it to read this file and does not keep it.</small>
            </label>
          )}
          {error && (
            <p className="error" role="alert">
              {error}
            </p>
          )}
          <div className="form-actions">
            <button className="button button-primary" type="submit" disabled={busy}>
              {busy ? 'Reading…' : 'Read file'}
            </button>
          </div>
          {formats.length > 0 && <KnownFormats formats={formats} />}
        </form>
      )}
      {stage.step === 'recognised' && (
        <RecognisedImport
          file={stage.file}
          format={stage.format}
          account={stage.account}
          password={stage.password}
          onImported={(batchId) => navigate(`/import?batch=${batchId}`)}
          onChooseColumns={
            stage.format.file === 'table' || stage.format.file === 'pdf'
              ? () => chooseColumns(stage.file, stage.account, stage.password)
              : undefined
          }
          onBack={() => setStage({ step: 'choose' })}
        />
      )}
      {stage.step === 'map' && (
        <MappingForm
          file={stage.file}
          account={stage.account}
          initial={stage.initial}
          profiles={stage.profiles}
          password={stage.password}
          onImported={(batchId) => navigate(`/import?batch=${batchId}`)}
          onBack={() => setStage({ step: 'choose' })}
        />
      )}
    </>
  );
}

function ImportResult({ batchId }: { batchId: string }) {
  const { settings, locale } = useAppData();
  const navigate = useNavigate();
  const [detail, setDetail] = useState<ImportDetail>();
  const [failure, setFailure] = useState<string>();

  useEffect(() => {
    api
      .importDetail(batchId)
      .then(setDetail)
      .catch((problem: unknown) => setFailure(problem instanceof Error ? problem.message : String(problem)));
  }, [batchId]);

  async function discard(fileName: string) {
    await api.discardImport(batchId);
    navigate('/import', { state: { notice: `Discarded the import of ${fileName}. Rows you already reviewed stay in the ledger.` } });
  }

  if (!detail) {
    return failure ? (
      <>
        <h1>Import a statement</h1>
        <p className="error" role="alert">
          This import could not be loaded: {failure}
        </p>
      </>
    ) : null;
  }

  const { batch, problems, statement } = detail;
  const date = (isoDate: string) => formatDate(isoDate, settings.dateFormat, locale);
  return (
    <>
      <h1>Import a statement</h1>
      <section className="settings-section" aria-labelledby="import-result">
        <h2 id="import-result">{batch.fileName}</h2>
        <ul className="import-counts">
          <li>
            <strong>{batch.added}</strong> new {batch.added === 1 ? 'row is' : 'rows are'} waiting for review
          </li>
          <li>
            <strong>{batch.duplicates}</strong> {batch.duplicates === 1 ? 'was' : 'were'} already imported
          </li>
          {batch.unreadable > 0 && (
            <li>
              <strong>{batch.unreadable}</strong> could not be read
            </li>
          )}
        </ul>
        {batch.fromAlerts > 0 && (
          <p>
            Email alerts had already brought in {batch.fromAlerts} of these {batch.fromAlerts === 1 ? 'transaction' : 'transactions'}; the
            statement replaced {batch.fromAlerts === 1 ? 'it' : 'them'} instead of adding {batch.fromAlerts === 1 ? 'it' : 'them'} twice.
          </p>
        )}
        {statement && (
          <p>
            The statement {statement.from ? `runs from ${date(statement.from)} to ${date(statement.to)} and` : `to ${date(statement.to)}`}{' '}
            closes at {formatAmount(statement.closing.amount, statement.closing.currency, locale)}. Once its rows are reviewed, the{' '}
            <Link to={`/accounts/${batch.accountId}`}>account</Link> shows whether the ledger agrees.
          </p>
        )}
        {problems.length > 0 && (
          <table className="ledger-table">
            <thead>
              <tr>
                <th scope="col">Line</th>
                <th scope="col">Problem</th>
                <th scope="col">Row in the file</th>
              </tr>
            </thead>
            <tbody>
              {problems.map((problem) => (
                <tr key={problem.lineNumber}>
                  <td className="numeric">{problem.lineNumber}</td>
                  <td>{problem.problem}</td>
                  <td className="faint">{problem.cells.filter((cell) => cell.trim()).join(' · ')}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
        <div className="form-actions">
          {batch.pending > 0 && (
            <Link className="button button-primary" to="/review">
              Review {batch.pending} {batch.pending === 1 ? 'row' : 'rows'}
            </Link>
          )}
          <Link className="button button-quiet" to="/import">
            Import another file
          </Link>
          {batch.pending + batch.unreadable > 0 && (
            <button className="button button-quiet" type="button" onClick={() => discard(batch.fileName)}>
              Discard this import
            </button>
          )}
        </div>
      </section>
    </>
  );
}
