import { api, type CurrentUser } from '../api';
import { Field } from '../components/Field';
import { GateForm } from '../components/GateForm';

type SetupScreenProps = {
  onSignedIn: (user: CurrentUser) => void;
};

export function SetupScreen({ onSignedIn }: SetupScreenProps) {
  async function createAccount(form: FormData) {
    const user = await api.createFirstAccount({
      displayName: String(form.get('displayName')),
      userName: String(form.get('userName')),
      password: String(form.get('password')),
    });
    onSignedIn(user);
  }

  return (
    <GateForm
      title="Set up dabu"
      intro="Create the first account. It looks after this server and everyone you add later."
      submitLabel="Create account"
      busyLabel="Creating account"
      onSubmit={createAccount}
    >
      <Field label="Your name" name="displayName" autoComplete="name" required maxLength={64} />
      <Field
        label="Username"
        name="userName"
        autoComplete="username"
        required
        pattern="[A-Za-z0-9._\-]{3,32}"
        hint="3 to 32 letters, digits, dots, dashes or underscores."
      />
      <Field
        label="Password"
        name="password"
        type="password"
        autoComplete="new-password"
        required
        minLength={12}
        hint="At least 12 characters."
      />
    </GateForm>
  );
}
