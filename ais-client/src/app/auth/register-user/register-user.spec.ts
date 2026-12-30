import { RegisterUser, REGISTERED_MESSAGE } from './register-user';
import { Screen } from '../../testing/screen';

const PATH = 'api/identity/auth/register';

async function fill(screen: Screen<RegisterUser>, changes: Record<string, string> = {}): Promise<void> {
  const values = {
    'Email': 'maria@example.com', 'Username': 'maria', 'FirstName': 'Maria', 'LastName': 'Petrova',
    'Password': 'K0st@123!', 'Confirm password': 'K0st@123!', ...changes,
  };
  for (const [label, value] of Object.entries(values)) await screen.type(label, value);
}

describe('RegisterUser', () => {
  it('sends the account, tells the user to check their email and leaves the page', async () => {
    const screen = new Screen(RegisterUser, { inputs: { redirectUrl: '/auth/login' } });
    await fill(screen);
    await screen.click('Register');
    const request = screen.request('POST', PATH);
    expect(request.request.body).toEqual({
      username: 'maria', email: 'maria@example.com', firstName: 'Maria', middleName: undefined, lastName: 'Petrova',
      password: 'K0st@123!', confirmPassword: 'K0st@123!', enable2Fa: false,
    });
    await screen.answer(request, null, 201);
    expect(screen.toasts).toEqual([{ message: REGISTERED_MESSAGE, type: 'success' }]);
    expect(REGISTERED_MESSAGE).toContain('Check your email');
    expect(screen.navigations).toEqual([{ target: '/auth/login' }]);
  });

  it('has no photo field: the server never stored a file (AIS-074)', () => {
    expect(new Screen(RegisterUser).element.querySelector('input[type=file]')).toBeNull();
  });

  it.each([
    [{ 'Email': 'no-address' }, 'Enter a valid email address'],
    [{ 'FirstName': 'Al' }, 'FirstName must be at least 3 characters'],
    [{ 'Confirm password': 'different' }, 'Passwords do not match'],
  ])('sends nothing for %o', async (changes, message) => {
    const screen = new Screen(RegisterUser);
    await fill(screen, changes as Record<string, string>);
    await screen.click('Register');
    screen.expectNoRequest(PATH);
    expect(screen.text).toContain(message);
  });

  it('shows why the server refused and stays on the page', async () => {
    const screen = new Screen(RegisterUser);
    await fill(screen);
    await screen.click('Register');
    await screen.refuse(screen.request('POST', PATH), 400, "Username 'maria' is already taken.");
    expect(screen.text).toContain("Username 'maria' is already taken.");
    expect(screen.navigations).toEqual([]);
  });

  it('does not follow a link to another site after registering', async () => {
    const screen = new Screen(RegisterUser, { inputs: { redirectUrl: 'https://evil.example' } });
    await fill(screen);
    await screen.click('Register');
    await screen.answer(screen.request('POST', PATH), null, 201);
    expect(screen.navigations).toEqual([{ target: '/home' }]);
  });
});
