import type { CurrentUser } from '../api';

type HomeScreenProps = {
  user: CurrentUser;
};

export function HomeScreen({ user }: HomeScreenProps) {
  return (
    <>
      <h1>Hello, {user.displayName}</h1>
      <p className="lead">Nothing to review yet. Accounts and imports arrive in the next versions.</p>
    </>
  );
}
