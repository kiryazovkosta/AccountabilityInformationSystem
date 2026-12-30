import { TestBed } from '@angular/core/testing';
import { SetupTwoFactor } from './setup-two-factor';
import { TwoFactorSetupStore } from '../two-factor-setup.store';
import { Screen } from '../../testing/screen';

const SETUP = 'api/identity/auth/2fa/setup';
const VERIFY = 'api/identity/auth/2fa/verify';

async function open(): Promise<Screen<SetupTwoFactor>> {
  const screen = new Screen(SetupTwoFactor);
  TestBed.inject(TwoFactorSetupStore).set('setup-token');
  await screen.settle();
  const request = screen.request('POST', SETUP);
  expect(request.request.body).toEqual({ setupToken: 'setup-token' });
  await screen.answer(request, { qrCodeBase64: 'data:image/png;base64,AAAA', manualEntryKey: 'ABCD EFGH' });
  return screen;
}

describe('SetupTwoFactor', () => {
  it('goes to the sign-in page without a setup token', () => {
    const screen = new Screen(SetupTwoFactor);
    screen.expectNoRequest(SETUP);
    expect(screen.navigations[0].target).toEqual(['/auth/login']);
  });

  it('shows the QR code, checks the code and then shows the recovery codes once', async () => {
    const screen = await open();
    expect(screen.text).toContain('ABCD EFGH');
    expect(screen.button('Enable Two-Factor Authentication').disabled).toBe(true);
    await screen.type('Enter the 6-digit code', '123456');
    await screen.click('Enable Two-Factor Authentication');
    const verify = screen.request('POST', VERIFY);
    expect(verify.request.body).toEqual({ setupToken: 'setup-token', code: '123456' });
    await screen.answer(verify, { recoveryCodes: ['AAAA-1', 'BBBB-2'] });
    expect(Array.from(screen.element.querySelectorAll('code')).map(c => c.textContent)).toEqual(['AAAA-1', 'BBBB-2']);
    expect(TestBed.inject(TwoFactorSetupStore).token()).toBeUndefined();
  });

  it('shows the reason of the server, not always "invalid code" (AIS-094)', async () => {
    const screen = await open();
    await screen.type('Enter the 6-digit code', '123456');
    await screen.click('Enable Two-Factor Authentication');
    await screen.refuse(screen.request('POST', VERIFY), 401, 'The account is locked.');
    expect(screen.element.querySelector('.error-summary')?.textContent).toBe('The account is locked.');
    expect(screen.toasts).toEqual([]);
  });
});
