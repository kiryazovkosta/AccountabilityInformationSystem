import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { HttpErrorService } from './http-error.service';
import { ToastService } from '../../shared/toast/toast-service';

function setup() {
  const shown: { message: string; type: string }[] = [];
  TestBed.configureTestingModule({
    providers: [
      provideZonelessChangeDetection(),
      provideRouter([]),
      { provide: ToastService, useValue: { show: (message: string, type: string) => shown.push({ message, type }) } },
    ],
  });
  return { service: TestBed.inject(HttpErrorService), shown };
}

describe('HttpErrorService', () => {
  it('shows the server message for a rate-limited request as a warning', () => {
    const { service, shown } = setup();
    service.handle(new HttpErrorResponse({
      status: 429,
      error: { status: 429, detail: 'Too many requests. Please wait a moment and try again.' },
    }));
    expect(shown).toEqual([{ message: 'Too many requests. Please wait a moment and try again.', type: 'warning' }]);
  });

  it('falls back to a friendly message when a 429 has no body', () => {
    const { service, shown } = setup();
    service.handle(new HttpErrorResponse({ status: 429 }));
    expect(shown[0].message).toBe('Too many attempts. Please wait a moment and try again.');
  });

  it('says that the server cannot be reached when there is no answer', () => {
    const { service } = setup();
    service.handle(new HttpErrorResponse({ status: 0, error: new ProgressEvent('error') }), { toast: false });
    expect(service.errorDetail()).toBe('The server cannot be reached. Please check your connection and try again.');
  });

  it('says that the server is starting when a 503 has no problem details', () => {
    const { service } = setup();
    service.handle(new HttpErrorResponse({ status: 503, error: '<html></html>' }), { toast: false });
    expect(service.errorDetail()).toBe('The server is starting. Please try again in a minute.');
  });

  it('shows the lockout message the server sends with a 401', () => {
    const { service, shown } = setup();
    const lockout = 'Too many failed attempts. The account is locked for a few minutes; try again later.';
    service.handle(new HttpErrorResponse({ status: 401, error: { status: 401, detail: lockout } }));
    expect(shown[0].message).toBe(lockout);
    expect(service.errorDetail()).toBe(lockout);
  });
});
