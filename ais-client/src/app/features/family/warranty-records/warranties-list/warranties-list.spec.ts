import { WarrantiesList } from './warranties-list';
import { Screen, ScreenOptions } from '../../../../testing/screen';

const PATH = 'api/family/warranty-records';
const record = (id: string) => ({
  id, warrantyBrandName: 'Acme', model: id, purchaseDate: '2026-01-01', duration: 24, endDate: '2028-01-01',
  receiptExists: true, frontImageExists: false, backImageExists: false, status: 'Active',
});
const page = (number: number, totalPages: number, ...ids: string[]) => ({
  page: number, pageSize: 10, totalCount: ids.length, totalPages, hasPreviousPage: number > 1, hasNextPage: number < totalPages, items: ids.map(record),
});

function open(pageParam: string | undefined, options: ScreenOptions = {}): Screen<WarrantiesList> {
  return new Screen(WarrantiesList, { user: { id: 'u1' }, inputs: { page: pageParam }, ...options });
}

describe('WarrantiesList', () => {
  it('reads the page of the address and shows its records', async () => {
    const screen = open('2');
    await screen.settle();
    const request = screen.http.match(r => r.url.endsWith(PATH)).at(-1)!;
    expect(request.request.params.get('page')).toBe('2');
    await screen.answer(request, page(2, 3, 'TV', 'Phone'));
    expect(screen.element.querySelectorAll('tbody tr')).toHaveLength(2);
    expect(screen.navigations).toEqual([]);
  });

  it('goes to the last page that exists after deleting the only record of the last page (AIS-093)', async () => {
    const screen = open('2');
    await screen.settle();
    await screen.answer(screen.http.match(r => r.url.endsWith(PATH)).at(-1)!, page(2, 2, 'TV'));
    await screen.click('Delete');
    await screen.answer(screen.request('DELETE', `${PATH}/TV`), null, 204);
    await screen.answer(screen.request('GET', PATH), page(2, 1));
    expect(screen.navigations).toEqual([
      expect.objectContaining({ extras: expect.objectContaining({ queryParams: { page: 1 }, replaceUrl: true }) }),
    ]);
  });

  it('stays on page 1 when there are no records at all', async () => {
    const screen = open(undefined);
    await screen.answer(screen.request('GET', PATH), page(1, 0));
    expect(screen.navigations).toEqual([]);
  });

  it('deletes nothing when the question is answered with no', async () => {
    const screen = open(undefined, { confirm: false });
    await screen.answer(screen.request('GET', PATH), page(1, 1, 'TV'));
    await screen.click('Delete');
    screen.expectNoRequest(`${PATH}/TV`);
    expect(screen.questions).toEqual(['Delete warranty record']);
  });

  it('says so when the list cannot be read', async () => {
    const screen = open(undefined);
    await screen.refuse(screen.request('GET', PATH), 500, 'x');
    expect(screen.text).toContain('Failed to load warranty records.');
  });
});
