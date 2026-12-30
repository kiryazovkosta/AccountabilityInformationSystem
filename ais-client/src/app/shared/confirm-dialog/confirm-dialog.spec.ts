import { TestBed } from '@angular/core/testing';
import { ConfirmDialog } from './confirm-dialog/confirm-dialog';
import { ConfirmDialogService } from './confirm-dialog-service';

function open() {
  const fixture = TestBed.createComponent(ConfirmDialog);
  const service = TestBed.inject(ConfirmDialogService);
  const answer = service.confirm({ title: 'Delete?', message: 'Really?', confirmText: 'Delete' });
  fixture.detectChanges();
  const element = fixture.nativeElement as HTMLElement;
  const button = (label: string) => Array.from(element.querySelectorAll('button')).find(b => b.textContent?.trim() === label)!;
  return { fixture, element, service, answer, button };
}

describe('ConfirmDialog', () => {
  it('answers yes only for the confirm button', async () => {
    const { answer, button, element, fixture } = open();
    expect(element.querySelector('[role=alertdialog]')?.getAttribute('aria-label')).toBe('Delete?');
    button('Delete').click();
    expect(await answer).toBe(true);
    fixture.detectChanges();
    expect(element.querySelector('[role=alertdialog]')).toBeNull();
  });

  it('answers no for Cancel', async () => {
    const { answer, button } = open();
    button('Cancel').click();
    expect(await answer).toBe(false);
  });

  it('answers no for the Escape key', async () => {
    const { answer } = open();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    expect(await answer).toBe(false);
  });

  it('answers no to the first question when a second one is asked', async () => {
    const { answer, service } = open();
    void service.confirm({ title: 'Second', message: '' });
    expect(await answer).toBe(false);
  });
});
