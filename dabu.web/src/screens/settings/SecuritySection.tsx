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
    <section className="section" aria-labelledby="security-heading">
      <h2 id="security-heading" className="section-title">
        Sign-in and security
      </h2>
      {overview && (
        <div className="rows group">
          <TwoStepPanel overview={overview} onChanged={load} />
          <PasskeyPanel overview={overview} onChanged={load} />
          {overview.externalLogin && (
            <ExternalLoginPanel name={overview.externalLogin.name} linked={overview.externalLogin.linked} onChanged={load} />
          )}
        </div>
      )}
    </section>
  );
}
