import { Coin } from '../../components/Coin';
import { AccountForm } from '../AccountForm';

export function Welcome({ name }: { name: string }) {
  return (
    <div className="welcome">
      <Coin size={76} />
      <h1>Welcome, {name}</h1>
      <p className="lead">Start with one account. You can add the rest whenever you like.</p>
      <section className="card welcome-card" aria-label="Your first account">
        <AccountForm submitLabel="Continue" />
      </section>
      <p className="faint">Everything you enter stays on this server.</p>
    </div>
  );
}
