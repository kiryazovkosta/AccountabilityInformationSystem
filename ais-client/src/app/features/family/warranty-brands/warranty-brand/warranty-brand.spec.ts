import { WarrantyBrand } from './warranty-brand';
import { Screen } from '../../../../testing/screen';

const PATH = 'api/family/warranty-brands/wb_1';

describe('WarrantyBrand', () => {
  it('shows the brand and goes back to the list', async () => {
    const screen = new Screen(WarrantyBrand, { inputs: { id: 'wb_1' } });
    await screen.answer(screen.request('GET', PATH), { id: 'wb_1', name: 'Acme', logo: null });
    expect(Array.from(screen.element.querySelectorAll('dd')).map(d => d.textContent)).toEqual(['Acme', '-']);
    await screen.click('Back to list');
    expect(screen.navigations[0].target).toEqual(['/family/warranty-brands']);
  });

  it('says so when the brand cannot be read', async () => {
    const screen = new Screen(WarrantyBrand, { inputs: { id: 'wb_1' } });
    await screen.refuse(screen.request('GET', PATH), 404, 'x');
    expect(screen.text).toContain('Failed to load the warranty brand.');
  });
});
