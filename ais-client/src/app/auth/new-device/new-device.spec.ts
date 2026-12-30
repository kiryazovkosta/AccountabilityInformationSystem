import { TestBed } from '@angular/core/testing';
import { NewDevice } from './new-device';
import { TwoFactorSetupStore } from '../two-factor-setup.store';
import { Screen } from '../../testing/screen';

const PATH = 'api/identity/auth/2fa/new-device';

async function submit(): Promise<Screen<NewDevice>> {
  const screen = new Screen(NewDevice);
  await screen.type('Username', 'maria');
  await screen.type('Password', 'K0st@123!');
  await screen.type('Recovery Code', 'AAAA-1');
  await screen.click('Log In');
  return screen;
}

describe('NewDevice', () => {
  it('continues with the setup of a new authenticator', async () => {
    const screen = await submit();
    const request = screen.request('POST', PATH);
    expect(request.request.body).toEqual({ username: 'maria', password: 'K0st@123!', recoveryCode: 'AAAA-1' });
    await screen.answer(request, { requiresTwoFactorSetup: true, setupToken: 'setup-token' }, 202);
    expect(TestBed.inject(TwoFactorSetupStore).token()).toBe('setup-token');
    expect(screen.navigations[0].target).toEqual(['/auth/setup-2fa']);
  });

  it('shows why the server refused', async () => {
    const screen = await submit();
    await screen.refuse(screen.request('POST', PATH), 401, 'Invalid username, password or recovery code!');
    expect(screen.text).toContain('Invalid username, password or recovery code!');
    expect(screen.navigations).toEqual([]);
  });

  it('asks for every field', async () => {
    const screen = new Screen(NewDevice);
    await screen.click('Log In');
    screen.expectNoRequest(PATH);
    expect(screen.text).toContain('Recovery code is required!');
  });
});
