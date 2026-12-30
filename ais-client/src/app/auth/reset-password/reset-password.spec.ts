import { ResetPassword } from './reset-password';
import { Screen } from '../../testing/screen';

const PATH = 'api/identity/auth/reset-password';

async function submit(newPassword: string, confirm = newPassword): Promise<Screen<ResetPassword>> {
  const screen = new Screen(ResetPassword, { inputs: { userId: 'u1', code: 'abc' } });
  await screen.type('New Password', newPassword);
  await screen.type('Confirm Password', confirm);
  await screen.click('Reset Password');
  return screen;
}

describe('ResetPassword', () => {
  it('sends the code of the link, says so and opens the sign-in page (AIS-094)', async () => {
    const screen = await submit('N3w@Passw0rd!');
    const request = screen.request('POST', PATH);
    expect(request.request.body).toEqual({
      userId: 'u1', code: 'abc', newPassword: 'N3w@Passw0rd!', confirmPassword: 'N3w@Passw0rd!',
    });
    await screen.answer(request, null, 204);
    expect(screen.toasts[0]).toEqual({ message: 'Your password was changed. Sign in with the new one.', type: 'success' });
    expect(screen.navigations[0].target).toEqual(['/auth/login']);
  });

  it('stays on the page when the link has expired', async () => {
    const screen = await submit('N3w@Passw0rd!');
    await screen.refuse(screen.request('POST', PATH), 400, 'Invalid token.');
    expect(screen.text).toContain('Invalid token.');
    expect(screen.navigations).toEqual([]);
  });

  it.each([['N3w@Passw0rd!', 'other', 'Passwords do not match.'], ['', '', 'Please confirm your password.']])(
    'sends nothing for "%s" and "%s"', async (password, confirm, message) => {
      const screen = await submit(password, confirm);
      screen.expectNoRequest(PATH);
      expect(screen.text).toContain(message);
    });
});
