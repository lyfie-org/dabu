import { api, type CurrentUser } from '../api';
import { Field } from '../components/Field';
import { GateForm } from '../components/GateForm';

type SignInScreenProps = {
  onSignedIn: (user: CurrentUser) => void;
};

export function SignInScreen({ onSignedIn }: SignInScreenProps) {
  async function signIn(form: FormData) {
    const user = await api.signIn({
      userName: String(form.get('userName')),
      password: String(form.get('password')),
    });
    onSignedIn(user);
  }

  return (
    <GateForm title="Sign in" intro="Welcome back." submitLabel="Sign in" busyLabel="Signing in" onSubmit={signIn}>
      <Field label="Username" name="userName" autoComplete="username" required />
      <Field label="Password" name="password" type="password" autoComplete="current-password" required />
    </GateForm>
  );
}
