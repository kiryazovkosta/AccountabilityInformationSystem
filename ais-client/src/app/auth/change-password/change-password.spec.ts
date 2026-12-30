import { ChangePassword } from './change-password';
import { Screen } from '../../testing/screen';

const PATH = 'api/identity/auth/change-password';

async function fill(screen: Screen<ChangePassword>, confirm = 'N3w@Passw0rd!'): Promise<void> {
  await screen.type('Current Password', 'K0st@123!');
  await screen.type('New Password', 'N3w@Passw0rd!');
  await screen.type('Confirm New Password', confirm);
  await screen.click('Change');
}

describe('ChangePassword', () => {
  it('says that the password was changed and empties the form (AIS-094)', async () => {
    const screen = new Screen(ChangePassword);
    await fill(screen);
    const request = screen.request('POST', PATH);
    expect(request.request.body).toEqual({
      oldPassword: 'K0st@123!', newPassword: 'N3w@Passw0rd!', confirmPassword: 'N3w@Passw0rd!', code: '',
    });
    await screen.answer(request, null, 204);
    expect(screen.toasts[0].message).toContain('Your password was changed');
    expect(Array.from(screen.element.querySelectorAll('input')).map(i => i.value)).toEqual(['', '', '', '']);
  });

  it('shows the answer of the server and no success message when it refuses', async () => {
    const screen = new Screen(ChangePassword);
    await fill(screen);
    await screen.refuse(screen.request('POST', PATH), 400, 'Incorrect password.');
    expect(screen.text).toContain('Incorrect password.');
    expect(screen.toasts).toEqual([]);
  });

  it('sends nothing when the new passwords differ', async () => {
    const screen = new Screen(ChangePassword);
    await fill(screen, 'other');
    screen.expectNoRequest(PATH);
    expect(screen.text).toContain('Passwords do not match');
  });
});
