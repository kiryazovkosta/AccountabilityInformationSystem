import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { Warranty } from './warranty';

async function renderReceipt(contentType: string, originalFileName: string): Promise<HTMLElement> {
  TestBed.configureTestingModule({
    imports: [Warranty],
    providers: [provideZonelessChangeDetection(), provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
  });
  const fixture = TestBed.createComponent(Warranty);
  fixture.componentRef.setInput('id', 'wr_1');
  fixture.detectChanges();
  TestBed.inject(HttpTestingController).expectOne(request => request.url.endsWith('/wr_1')).flush({
    id: 'wr_1',
    warrantyBrand: { id: 'wb_1', name: 'Brand' },
    model: 'X-One',
    purchaseDate: '2026-01-01',
    endDate: '2028-01-01',
    duration: 24,
    receipt: { id: 'sf_1', originalFileName, contentType, sizeBytes: 10, url: 'https://files.example/receipt?sig=1' },
  });
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('Warranty details (AIS-057)', () => {
  it('shows a PDF receipt as a link', async () => {
    const page = await renderReceipt('application/pdf', 'my receipt.pdf');
    const link = page.querySelector<HTMLAnchorElement>('a.warranty-file-link');
    expect(link?.textContent).toContain('my receipt.pdf');
    expect(link?.href).toBe('https://files.example/receipt?sig=1');
    expect(link?.rel).toBe('noopener');
    expect(page.querySelector('img')).toBeNull();
  });

  it('still shows a photo of a receipt', async () => {
    const page = await renderReceipt('image/jpeg', 'receipt.jpg');
    expect(page.querySelector('img')?.src).toBe('https://files.example/receipt?sig=1');
    expect(page.querySelector('a')).toBeNull();
  });
});
