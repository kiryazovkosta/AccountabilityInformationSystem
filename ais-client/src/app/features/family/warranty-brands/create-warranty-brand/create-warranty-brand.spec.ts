import { CreateWarrantyBrand } from './create-warranty-brand';
import { Screen } from '../../../../testing/screen';

const PATH = 'api/family/warranty-brands';

async function submit(name: string): Promise<Screen<CreateWarrantyBrand>> {
  const screen = new Screen(CreateWarrantyBrand, { user: { id: 'u1' } });
  if (name) await screen.type('Name', name);
  await screen.click('Save Brand');
  return screen;
}

describe('CreateWarrantyBrand', () => {
  it('saves the brand without an empty logo and opens the list', async () => {
    const screen = await submit('Acme');
    const request = screen.request('POST', PATH);
    const form = request.request.body as FormData;
    expect([form.get('name'), form.has('logo')]).toEqual(['Acme', false]);
    await screen.answer(request, { id: 'wb_1' }, 201);
    expect(screen.navigations[0].target).toEqual(['/family/warranty-brands']);
  });

  it('keeps the form open and names the brand that exists already', async () => {
    const screen = await submit('Acme');
    await screen.refuse(screen.request('POST', PATH), 409, 'exists');
    expect(screen.text).toContain('A brand named "Acme" already exists.');
    expect(screen.navigations).toEqual([]);
  });

  it('asks for a name', async () => {
    const screen = await submit('');
    screen.http.expectNone(r => r.method === 'POST');
    expect(screen.text).toContain('Name is required.');
  });
});
