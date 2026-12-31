import { useCallback, useEffect, useState } from 'react';
import { api, type Session } from '../../api';
import { MailSection } from './MailSection';
import { PreferencesSection } from './PreferencesSection';
import { SecuritySection } from './SecuritySection';
import { SessionList } from './SessionList';

export function SettingsScreen() {
  const [sessions, setSessions] = useState<Session[]>([]);

  const loadSessions = useCallback(() => {
    api.sessions().then(setSessions);
  }, []);

  useEffect(loadSessions, [loadSessions]);

  return (
    <>
      <h1>Settings</h1>
      <PreferencesSection />
      <MailSection />
      <SecuritySection />
      <section className="section" aria-labelledby="sessions-heading">
        <h2 id="sessions-heading" className="section-title">
          Signed-in devices
        </h2>
        <SessionList sessions={sessions} onChanged={loadSessions} />
      </section>
    </>
  );
}
