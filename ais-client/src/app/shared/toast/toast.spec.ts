import { TestBed } from '@angular/core/testing';
import { ToastService } from './toast-service';
import { Toaster } from './toaster/toaster';

describe('Toaster', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('shows a message and hides it after its time', () => {
    const fixture = TestBed.createComponent(Toaster);
    const toasts = TestBed.inject(ToastService);
    toasts.show('Short');
    toasts.show('Long', 'success', 15_000);
    const shown = () => {
      fixture.detectChanges();
      return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('.toast')).map(t => t.textContent?.trim());
    };
    expect(shown()).toEqual(['Short', 'Long']);
    vi.advanceTimersByTime(5_000);
    expect(shown()).toEqual(['Long']);
    vi.advanceTimersByTime(10_000);
    expect(shown()).toEqual([]);
  });

  it('hides a message when it is clicked', () => {
    const fixture = TestBed.createComponent(Toaster);
    TestBed.inject(ToastService).show('Hello');
    fixture.detectChanges();
    (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('.toast')!.click();
    expect(TestBed.inject(ToastService).toasts()).toEqual([]);
  });
});
