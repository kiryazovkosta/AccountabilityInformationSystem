import { IkunksList } from './ikunks-list';
import { Screen } from '../../../../testing/screen';

const PATH = 'api/flow/ikunks';

describe('IkunksList', () => {
  it('shows the ikunks in the order of the server', async () => {
    const screen = new Screen(IkunksList);
    await screen.answer(screen.request('GET', PATH), {
      items: [{ id: 'a', name: '001', fullName: 'First', orderPosition: 1 }, { id: 'b', name: '002', fullName: 'Second', orderPosition: 2 }],
    });
    expect(Array.from(screen.element.querySelectorAll('li')).map(l => l.textContent)).toEqual(['1.001 — First', '2.002 — Second']);
  });

  it.each([[{ items: [] }, 200, 'No features available.'], [{ detail: 'x' }, 500, 'Failed to load features.']])(
    'handles %o with status %i', async (body, status, message) => {
      const screen = new Screen(IkunksList);
      await screen.answer(screen.request('GET', PATH), body, status);
      expect(screen.text).toContain(message);
    });
});
