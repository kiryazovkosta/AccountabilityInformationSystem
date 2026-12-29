import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection, signal } from '@angular/core';
import { WarrantyRecordsService } from './warranty-records.service';
import { AuthService } from '../../../../core/auth/auth.service';
import { apiUrl, Endpoints } from '../../../../core/http/endpoints-config';

describe('WarrantyRecordsService', () => {
  let service: WarrantyRecordsService;
  let backend: HttpTestingController;
  const userId = signal<string | null>(null);

  beforeEach(() => {
    userId.set(null);
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { userId } },
      ],
    });
    service = TestBed.inject(WarrantyRecordsService);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it('does not load the list while signed out', () => {
    TestBed.tick();
    backend.expectNone(() => true);
  });

  it('loads the requested page once a user signs in', () => {
    userId.set('u1');
    service.page.set(3);
    TestBed.tick();
    const req = backend.expectOne(r => r.url === apiUrl(Endpoints.warrantyRecords));
    expect(req.request.params.get('page')).toBe('3');
    expect(req.request.params.get('pageSize')).toBe('10');
    req.flush({ items: [], page: 3, pageSize: 10, totalCount: 0 });
  });

  it('goes back to the first page on logout', () => {
    userId.set('u1');
    service.page.set(4);
    TestBed.tick();
    backend.expectOne(r => r.url === apiUrl(Endpoints.warrantyRecords)).flush({ items: [] });

    userId.set(null);
    TestBed.tick();
    expect(service.page()).toBe(1);
  });

  it('posts the form fields and only the files that were chosen', () => {
    const receipt = new File(['%PDF-'], 'r.pdf', { type: 'application/pdf' });
    service.create({
      warrantyBrandId: 'b1', model: 'X1', purchaseDate: '2026-01-02', duration: 24, receipt,
    } as never).subscribe();

    const req = backend.expectOne(apiUrl(Endpoints.warrantyRecords));
    const body = req.request.body as FormData;
    expect(req.request.method).toBe('POST');
    expect(body.get('warrantyBrandId')).toBe('b1');
    expect(body.get('duration')).toBe('24');
    expect(body.get('receipt')).toBeInstanceOf(File);
    expect(body.has('frontImage')).toBe(false);
    expect(body.has('backImage')).toBe(false);
    req.flush({});
  });

  it('escapes the id when deleting', () => {
    service.delete('a/b').subscribe();
    const req = backend.expectOne(apiUrl(Endpoints.warrantyRecords, 'a/b'));
    expect(req.request.url.endsWith('/a%2Fb')).toBe(true);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });
});
