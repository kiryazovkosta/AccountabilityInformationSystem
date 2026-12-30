import { UsersList } from './users-list';
import { Screen, ScreenOptions } from '../../../../testing/screen';

const PATH = 'api/admin/users';
const user = (id: string, changes: object = {}) => ({
  id, username: id, email: `${id}@example.com`, firstName: 'F', middleName: null, lastName: 'L',
  isConfirmed: true, isLocked: false, roles: ['Member'], ...changes,
});

async function open(options: ScreenOptions = {}): Promise<Screen<UsersList>> {
  const screen = new Screen(UsersList, { user: { id: 'boss', admin: true }, ...options });
  await screen.answer(screen.request('GET', PATH), [
    user('boss', { roles: ['Admin'] }), user('maria'), user('ivan', { isLocked: true }),
  ]);
  return screen;
}

describe('UsersList (AIS-070)', () => {
  it('asks for nothing when the user is not an administrator', () => {
    new Screen(UsersList, { user: { id: 'maria' } }).expectNoRequest(PATH);
  });

  it('has no buttons for the own account', async () => {
    const screen = await open();
    expect(screen.row('boss@').querySelectorAll('button')).toHaveLength(0);
    expect(screen.row('boss@').textContent).toContain('You');
  });

  it('locks an account after a question and reads the list again', async () => {
    const screen = await open();
    await screen.click('Lock', screen.row('maria@'));
    expect(screen.questions).toEqual(['Lock maria?']);
    await screen.answer(screen.request('POST', `${PATH}/maria/lock`), null, 204);
    expect(screen.toasts).toEqual([{ message: 'maria is locked.', type: 'success' }]);
    screen.request('GET', PATH);
  });

  it('changes nothing when the question is answered with no', async () => {
    const screen = await open({ confirm: false });
    await screen.click('Lock', screen.row('maria@'));
    await screen.click('Reset 2FA', screen.row('maria@'));
    screen.expectNoRequest('/lock');
    screen.expectNoRequest('/reset-two-factor');
  });

  it('unlocks a locked account', async () => {
    const screen = await open();
    await screen.click('Unlock', screen.row('ivan@'));
    await screen.answer(screen.request('POST', `${PATH}/ivan/unlock`), null, 204);
    expect(screen.toasts[0].message).toBe('ivan can sign in again.');
  });

  it('resets two-factor authentication after a question', async () => {
    const screen = await open();
    await screen.click('Reset 2FA', screen.row('maria@'));
    await screen.answer(screen.request('POST', `${PATH}/maria/reset-two-factor`), null, 204);
    expect(screen.toasts[0].message).toContain('was reset');
  });

  it('changes the roles, but never to none', async () => {
    const screen = await open();
    await screen.click('Roles', screen.row('maria@'));
    const box = (role: string) => Array.from(screen.row('maria@').querySelectorAll('label'))
      .find(l => l.textContent?.trim() === role)!.querySelector('input')!;
    expect(box('Member').checked).toBe(true);
    box('Member').click();
    await screen.settle();
    expect(screen.button('Save').disabled).toBe(true);
    box('FlowUser').click();
    await screen.settle();
    await screen.click('Save');
    const request = screen.request('PUT', `${PATH}/maria/roles`);
    expect(request.request.body).toEqual({ roles: ['FlowUser'] });
    await screen.answer(request, null, 204);
    expect(screen.toasts[0].message).toBe('The roles of maria were changed.');
  });

  it('shows the reason and opens the buttons again when the server refuses', async () => {
    const screen = await open();
    await screen.click('Unlock', screen.row('ivan@'));
    await screen.refuse(screen.request('POST', `${PATH}/ivan/unlock`), 404, 'User not found.');
    expect(screen.toasts).toEqual([{ message: 'User not found.', type: 'info' }]);
    expect(screen.button('Unlock').disabled).toBe(false);
  });
});
