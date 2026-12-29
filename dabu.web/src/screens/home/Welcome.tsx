import { Link } from 'react-router';
import { Bank, Tray, UploadSimple } from '@phosphor-icons/react';
import { Coin } from '../../components/Coin';

const steps = [
  { to: '/accounts', icon: Bank, title: 'Add an account', text: 'Name it and give today’s balance. Everything else hangs off it.' },
  { to: '/import', icon: UploadSimple, title: 'Bring in a statement', text: 'CSV, Excel, PDF, OFX and more. Nothing leaves your server.' },
  { to: '/review', icon: Tray, title: 'Review what came in', text: 'Confirm payees and categories once; rules remember the rest.' },
];

export function Welcome({ name }: { name: string }) {
  return (
    <div className="welcome">
      <Coin size={72} />
      <p className="eyebrow">Welcome to dabu</p>
      <h1>Hello, {name}</h1>
      <p className="lead">
        Start by <Link to="/accounts">adding an account</Link> with today&rsquo;s balance.
      </p>
      <ol className="welcome-steps">
        {steps.map(({ to, icon: Icon, title, text }, index) => (
          <li key={to}>
            <Link to={to} className="destination">
              <span className="destination-icon">
                <Icon weight="duotone" size={22} />
              </span>
              <span className="destination-text">
                <strong>
                  {index + 1}. {title}
                </strong>
                <small>{text}</small>
              </span>
            </Link>
          </li>
        ))}
      </ol>
    </div>
  );
}
