import { TestBed } from '@angular/core/testing';
import { Injector, provideZonelessChangeDetection, signal } from '@angular/core';
import { form } from '@angular/forms/signals';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { CreateWarrantyRecord, createWarrantyRecordSchema, MAX_DURATION_MONTHS, WarrantyRecordForm } from './create-warranty-record';

function durationErrors(duration: number): string[] {
  TestBed.configureTestingModule({ providers: [provideZonelessChangeDetection()] });
  const model = signal<WarrantyRecordForm>({
    warrantyBrandId: 'wb_1',
    model: 'X-One',
    purchaseDate: '2026-01-01',
    duration,
    receipt: null,
    frontImage: null,
    backImage: null,
  });
  const tree = form(model, createWarrantyRecordSchema, { injector: TestBed.inject(Injector) });
  return tree.duration().errors().map(error => error.message ?? '');
}

describe('create warranty record form', () => {
  it('accepts a duration up to the API limit', () => {
    expect(durationErrors(MAX_DURATION_MONTHS)).toEqual([]);
  });

  it('rejects a duration the API would refuse (AIS-010)', () => {
    expect(durationErrors(2_000_000_000)).toEqual([`Duration must not exceed ${MAX_DURATION_MONTHS} months.`]);
  });

  it('still rejects zero months', () => {
    expect(durationErrors(0)).toEqual(['Duration must be at least 1 month.']);
  });
});

describe('create warranty record files (AIS-057)', () => {
  async function renderForm() {
    TestBed.configureTestingModule({
      imports: [CreateWarrantyRecord],
      providers: [provideZonelessChangeDetection(), provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const fixture = TestBed.createComponent(CreateWarrantyRecord);
    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    const [receipt, front] = Array.from(page.querySelectorAll<HTMLInputElement>('input[type=file]'));
    const choose = async (input: HTMLInputElement, files: File[]) => {
      Object.defineProperty(input, 'files', { value: files, configurable: true });
      input.dispatchEvent(new Event('change'));
      await fixture.whenStable();
    };
    return { page, receipt, front, choose };
  }

  const pdf = new File(['%PDF'], 'r.pdf', { type: 'application/pdf' });

  it('offers PDF for the receipt only', async () => {
    const { receipt, front } = await renderForm();
    expect(receipt.accept).toBe('.jpg,.jpeg,.png,.pdf');
    expect(front.accept).toBe('.jpg,.jpeg,.png');
  });

  it('shows what is wrong with a file at once, and forgets it when the file is removed', async () => {
    const { page, receipt, front, choose } = await renderForm();
    await choose(receipt, [pdf]);
    expect(page.textContent).not.toContain('The file must be');

    await choose(front, [pdf]);
    expect(page.textContent).toContain('The file must be JPG or PNG.');

    await choose(front, []);
    expect(page.textContent).not.toContain('The file must be');
  });
});
