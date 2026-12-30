import { ForgotPassword } from './forgot-password';
import { Screen } from '../../testing/screen';

const PATH = 'api/identity/auth/forgot-password';

describe('ForgotPassword', () => {
  it('confirms without telling whether the account exists', async () => {
    const screen = new Screen(ForgotPassword);
    await screen.type('Username', 'maria');
    await screen.click('Send Reset Link');
    const request = screen.request('POST', PATH);
    expect(request.request.body).toEqual({ username: 'maria' });
    await screen.answer(request, null, 204);
    expect(screen.text).toContain('If an account with that username exists');
  });

  it('asks for the user name', async () => {
    const screen = new Screen(ForgotPassword);
    await screen.click('Send Reset Link');
    screen.expectNoRequest(PATH);
    expect(screen.text).toContain('Username is required.');
  });

  it('shows the error and keeps the form when there were too many requests', async () => {
    const screen = new Screen(ForgotPassword);
    await screen.type('Username', 'maria');
    await screen.click('Send Reset Link');
    await screen.refuse(screen.request('POST', PATH), 429, 'Too many requests. Please wait a moment and try again.');
    expect(screen.text).toContain('Too many requests.');
    expect(screen.button('Send Reset Link').disabled).toBe(false);
  });
});
