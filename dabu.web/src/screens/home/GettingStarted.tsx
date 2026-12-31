import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { ArrowRight, CheckCircle, PencilSimpleLine, UploadSimple, X } from '@phosphor-icons/react';
import { api } from '../../api';
import { useAppData } from '../../AppData';

const storageKey = 'dabu.gettingStarted';

export function GettingStarted() {
  const { accounts } = useAppData();
  const [shown, setShown] = useState(false);
  const firstAccount = accounts.find((account) => !account.closed);

  useEffect(() => {
    if (localStorage.getItem(storageKey) === 'done') {
      return;
    }
    api
      .imports(null)
      .then((batches) => setShown(batches.length === 0))
      .catch(() => setShown(false));
  }, []);

  if (!shown || !firstAccount) {
    return null;
  }

  function dismiss() {
    localStorage.setItem(storageKey, 'done');
    setShown(false);
  }

  return (
    <section className="card getting-started" aria-labelledby="getting-started">
      <div className="card-head">
        <h2 id="getting-started">What&rsquo;s next</h2>
        <button className="icon-button" type="button" onClick={dismiss} aria-label="Hide these steps">
          <X size={18} />
        </button>
      </div>
      <ul className="next-steps">
        <li className="next-step next-step-done">
          <CheckCircle weight="fill" size={24} />
          <span>
            <strong>Account added</strong>
            <small>{firstAccount.name}</small>
          </span>
        </li>
        <li>
          <Link to="/import" className="next-step">
            <UploadSimple size={24} />
            <span>
              <strong>Bring in a statement</strong>
              <small>Dabu reads it and fills in the rest</small>
            </span>
            <ArrowRight size={16} />
          </Link>
        </li>
        <li>
          <Link to={`/accounts/${firstAccount.id}`} className="next-step">
            <PencilSimpleLine size={24} />
            <span>
              <strong>Or add one by hand</strong>
              <small>It takes a few seconds</small>
            </span>
            <ArrowRight size={16} />
          </Link>
        </li>
      </ul>
    </section>
  );
}
