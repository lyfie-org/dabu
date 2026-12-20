import { useCallback, useEffect, useState } from 'react';
import { api, type SecurityOverview } from '../../api';
import { ExternalLoginPanel } from './ExternalLoginPanel';
import { PasskeyPanel } from './PasskeyPanel';
import { TwoStepPanel } from './TwoStepPanel';

export function SecuritySection() {
  const [overview, setOverview] = useState<SecurityOverview>();

  const load = useCallback(() => {
    api.security().then(setOverview);
  }, []);

  useEffect(load, [load]);

  return (
    <section className="settings-section" aria-labelledby="security-heading">
      <h2 id="security-heading">Sign-in and security</h2>
      {overview && (
        <>
          <div className="security-panel">
            <h3>Two-step sign-in</h3>
            <TwoStepPanel overview={overview} onChanged={load} />
          </div>
          <div className="security-panel">
            <h3>Passkeys</h3>
            <PasskeyPanel overview={overview} onChanged={load} />
          </div>
          {overview.externalLogin && (
            <div className="security-panel">
              <h3>Single sign-on</h3>
              <ExternalLoginPanel name={overview.externalLogin.name} linked={overview.externalLogin.linked} onChanged={load} />
            </div>
          )}
        </>
      )}
    </section>
  );
}
