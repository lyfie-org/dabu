import { useCallback, useEffect, useState } from 'react';
import { api, type PersonalSettings, type Session } from '../../api';
import { MailSection } from './MailSection';
import { PreferencesForm } from './PreferencesForm';
import { SecuritySection } from './SecuritySection';
import { SessionList } from './SessionList';

export function SettingsScreen() {
  const [settings, setSettings] = useState<PersonalSettings>();
  const [sessions, setSessions] = useState<Session[]>([]);

  const loadSessions = useCallback(() => {
    api.sessions().then(setSessions);
  }, []);

  useEffect(() => {
    api.settings().then(setSettings);
    loadSessions();
  }, [loadSessions]);

  return (
    <>
      <h1>Settings</h1>
      <section className="settings-section" aria-labelledby="preferences-heading">
        <h2 id="preferences-heading">Preferences</h2>
        {settings && <PreferencesForm saved={settings} />}
      </section>
      <MailSection />
      <SecuritySection />
      <section className="settings-section" aria-labelledby="sessions-heading">
        <h2 id="sessions-heading">Signed-in devices</h2>
        <SessionList sessions={sessions} onChanged={loadSessions} />
      </section>
    </>
  );
}
