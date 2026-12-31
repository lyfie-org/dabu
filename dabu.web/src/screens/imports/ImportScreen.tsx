import { useEffect, useState, type FormEvent } from 'react';
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router';
import { CaretLeft } from '@phosphor-icons/react';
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
import { Disclosure } from '../../components/Disclosure';
import { ErrorText } from '../../components/ErrorText';
import { Field } from '../../components/Field';
import { FileDrop } from '../../components/FileDrop';
import { Title } from '../../components/Title';
import { SelectField } from '../../components/SelectField';
import { formatDate } from '../../dates';
import { failureText } from '../../failure';
import { formatAmount } from '../../money';
import { KnownFormats } from './KnownFormats';
import { MappingForm } from './MappingForm';
import { RecentImports } from './RecentImports';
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
  const [accountId, setAccountId] = useState(
    searchParams.get('account') ?? (openAccounts.find((account) => account.kind === 'bank') ?? openAccounts[0])?.id ?? '',
  );
  const [stage, setStage] = useState<Stage>({ step: 'choose' });
  const [error, setError] = useState<string | undefined>((location.state as { notice?: string } | null)?.notice);
  const [busy, setBusy] = useState(false);
  const [formats, setFormats] = useState<StatementFormat[]>([]);
  const [lockedFile, setLockedFile] = useState<File>();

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

  async function read(file: File, password: string | null) {
    const account = openAccounts.find((candidate) => candidate.id === accountId);
    if (!account) {
      setError('Choose an account first.');
      return;
    }
    setBusy(true);
    setError(undefined);
    try {
      const uploaded = await api.uploadFile(file, password);
      setLockedFile(undefined);
      if (uploaded.recognised) {
        setStage({ step: 'recognised', file: uploaded, format: uploaded.recognised, account, password });
      } else {
        await chooseColumns(uploaded, account, password);
      }
    } catch (failure) {
      if (failure instanceof PasswordRequiredError) {
        setLockedFile(file);
      }
      if (!(failure instanceof PasswordRequiredError) || password !== null) {
        setError(failureText(failure));
      }
    } finally {
      setBusy(false);
    }
  }

  function unlock(event: FormEvent<HTMLFormElement>, file: File) {
    event.preventDefault();
    read(file, String(new FormData(event.currentTarget).get('password')));
  }

  if (openAccounts.length === 0) {
    return (
      <>
        <h1>Import</h1>
        <p className="empty">
          <Link to="/accounts">Add an account</Link> first, then bring in its statement.
        </p>
      </>
    );
  }

  return (
    <>
      <Title
        level={1}
        help={<>Download a statement from your bank and drop it here. Dabu skips anything it already has, so overlapping files are fine.</>}
      >
        Import
      </Title>
      {stage.step === 'choose' && (
        <>
          <section className="card form" aria-label="Choose a statement">
            <SelectField
              label="Statement for"
              options={openAccounts.map((account) => ({ value: account.id, label: account.name }))}
              value={accountId}
              onChange={setAccountId}
            />
            {lockedFile ? (
              <form className="form" onSubmit={(event) => unlock(event, lockedFile)} aria-label="Unlock the file">
                <Field
                  label={`Password for ${lockedFile.name}`}
                  name="password"
                  type="password"
                  autoComplete="off"
                  required
                  autoFocus
                  hint="Used once to open the file, never saved."
                />
                <div className="form-actions">
                  <button className="button button-primary" type="submit" disabled={busy}>
                    {busy ? 'Opening…' : 'Open'}
                  </button>
                  <button className="button button-quiet" type="button" onClick={() => setLockedFile(undefined)}>
                    Choose another file
                  </button>
                </div>
              </form>
            ) : (
              <FileDrop
                label="Drop a statement, or browse"
                detail="PDF, Excel, CSV and most bank formats"
                accept={acceptedFiles}
                busy={busy}
                onFile={(file) => read(file, null)}
              />
            )}
            <ErrorText>{error}</ErrorText>
            {formats.length > 0 && <KnownFormats formats={formats} />}
          </section>
          <RecentImports />
        </>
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
      .catch((problem: unknown) => setFailure(failureText(problem)));
  }, [batchId]);

  async function discard(fileName: string) {
    await api.discardImport(batchId);
    navigate('/import', { state: { notice: `Removed ${fileName}. Anything you already accepted stays.` } });
  }

  if (!detail) {
    return failure ? (
      <>
        <h1>Import</h1>
        <ErrorText>{failure}</ErrorText>
      </>
    ) : null;
  }

  const { batch, problems, statement } = detail;
  return (
    <>
      <header>
        <Link to="/import" className="back-link">
          <CaretLeft size={16} weight="bold" aria-hidden="true" />
          Import
        </Link>
        <h1>{batch.pending > 0 ? 'Ready to review' : 'All done'}</h1>
        <p className="lead">{batch.fileName}</p>
      </header>
      <section className="card import-result" aria-label="Import result">
        <dl className="figures">
          <div>
            <dt>New</dt>
            <dd>{batch.added}</dd>
          </div>
          <div>
            <dt>Already had</dt>
            <dd>{batch.duplicates + batch.fromAlerts}</dd>
          </div>
          {batch.unreadable > 0 && (
            <div>
              <dt>Couldn&rsquo;t read</dt>
              <dd>{batch.unreadable}</dd>
            </div>
          )}
          {statement && (
            <div>
              <dt>Closing balance, {formatDate(statement.to, settings.dateFormat, locale)}</dt>
              <dd>{formatAmount(statement.closing.amount, statement.closing.currency, locale)}</dd>
            </div>
          )}
        </dl>
        {problems.length > 0 && (
          <Disclosure summary={problems.length === 1 ? 'See the line we couldn’t read' : 'See the lines we couldn’t read'}>
            <ul className="problem-list">
              {problems.map((problem) => (
                <li key={problem.lineNumber}>
                  Line {problem.lineNumber}: {problem.problem}
                  <small>{problem.cells.filter((cell) => cell.trim()).join(' · ')}</small>
                </li>
              ))}
            </ul>
          </Disclosure>
        )}
        <div className="form-actions">
          {batch.pending > 0 ? (
            <Link className="button button-primary" to="/review">
              Review {batch.pending}
            </Link>
          ) : (
            <Link className="button button-primary" to={`/accounts/${batch.accountId}`}>
              See the account
            </Link>
          )}
          <Link className="button button-quiet" to="/import">
            Import another
          </Link>
          {batch.pending + batch.unreadable > 0 && (
            <button className="text-button button-danger" type="button" onClick={() => discard(batch.fileName)}>
              Undo import
            </button>
          )}
        </div>
      </section>
    </>
  );
}
