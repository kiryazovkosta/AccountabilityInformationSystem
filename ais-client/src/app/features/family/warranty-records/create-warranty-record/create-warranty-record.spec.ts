import { TestBed } from '@angular/core/testing';
import { Injector, provideZonelessChangeDetection, signal } from '@angular/core';
import { form } from '@angular/forms/signals';
import { createWarrantyRecordSchema, MAX_DURATION_MONTHS } from './create-warranty-record';
import { CreateWarrantyRecordRequest } from '../models/create-warranty-record.request';

function durationErrors(duration: number): string[] {
  TestBed.configureTestingModule({ providers: [provideZonelessChangeDetection()] });
  const model = signal<CreateWarrantyRecordRequest>({
    warrantyBrandId: 'wb_1',
    model: 'X-One',
    purchaseDate: '2026-01-01',
    duration,
    receipt: undefined,
    frontImage: undefined,
    backImage: undefined,
  } as CreateWarrantyRecordRequest);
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
