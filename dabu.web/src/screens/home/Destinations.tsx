import { Link } from 'react-router';
import { ArrowRight } from '@phosphor-icons/react';
import { accounts, bills, categories, importing, rates, review, rules, settings } from '../../components/destinations';

const places = [accounts, importing, review, bills, rules, categories, rates, settings];

export function Destinations() {
  return (
    <nav className="destinations" aria-labelledby="destinations-heading">
      <h2 id="destinations-heading" className="eyebrow">
        Go to
      </h2>
      <ul>
        {places.map(({ path, label, description, icon: Icon }) => (
          <li key={path}>
            <Link to={path} className="destination">
              <span className="destination-icon">
                <Icon weight="duotone" size={22} />
              </span>
              <span className="destination-text">
                <strong>{label}</strong>
                <small>{description}</small>
              </span>
              <ArrowRight className="destination-arrow" size={16} />
            </Link>
          </li>
        ))}
      </ul>
    </nav>
  );
}
