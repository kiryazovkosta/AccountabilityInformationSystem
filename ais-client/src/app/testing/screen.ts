import { provideZonelessChangeDetection, signal, Type } from '@angular/core';
import { HttpHeaders, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { httpErrorResponseInterceptor } from '../core/http/http-error-response.interceptor';
import { AuthService } from '../core/auth/auth.service';
import { ConfirmDialogOptions } from '../shared/confirm-dialog/confirm-dialog.model';
import { ConfirmDialogService } from '../shared/confirm-dialog/confirm-dialog-service';
import { Toast } from '../shared/toast/toast.model';
import { ToastService } from '../shared/toast/toast-service';

export interface ScreenOptions {
  inputs?: Record<string, unknown>;
  /** Replaces AuthService by one with this signed-in user. Leave out to use the real service. */
  user?: { id: string; admin?: boolean };
  /** What the user answers in the confirmation dialog. */
  confirm?: boolean;
}

/**
 * Renders one page with the real services against a fake server, and drives it the way a user does:
 * by labels, buttons and the text on the page. Router navigations and toasts are recorded, not carried out.
 */
export class Screen<T> {
  readonly navigations: { target: unknown; extras?: unknown }[] = [];
  readonly toasts: { message: string; type: Toast['type'] }[] = [];
  readonly questions: string[] = [];
  readonly fixture: ComponentFixture<T>;
  readonly http: HttpTestingController;

  constructor(component: Type<T>, options: ScreenOptions = {}) {
    const { user } = options;
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        provideHttpClient(withInterceptors([httpErrorResponseInterceptor])),
        provideHttpClientTesting(),
        {
          provide: ToastService,
          useValue: { show: (message: string, type: Toast['type'] = 'info') => this.toasts.push({ message, type }) },
        },
        {
          provide: ConfirmDialogService,
          useValue: {
            confirm: async (question: ConfirmDialogOptions) => {
              this.questions.push(question.title);
              return options.confirm ?? true;
            },
          },
        },
        ...(user
          ? [{ provide: AuthService, useValue: { userId: signal(user.id), isAdministrator: signal(user.admin ?? false) } }]
          : []),
      ],
    });
    const router = TestBed.inject(Router);
    router.navigate = async (target, extras) => !!this.navigations.push({ target, extras });
    router.navigateByUrl = async target => !!this.navigations.push({ target });
    this.http = TestBed.inject(HttpTestingController);
    this.fixture = TestBed.createComponent(component);
    for (const [name, value] of Object.entries(options.inputs ?? {})) {
      this.fixture.componentRef.setInput(name, value);
    }
    this.fixture.detectChanges();
  }

  get element(): HTMLElement {
    return this.fixture.nativeElement as HTMLElement;
  }

  get text(): string {
    return (this.element.textContent ?? '').replace(/\s+/g, ' ').trim();
  }

  button(label: string, within: ParentNode = this.element): HTMLButtonElement {
    const found = Array.from(within.querySelectorAll('button')).find(b => b.textContent?.trim() === label);
    if (!found) throw new Error(`No button "${label}" in: ${this.text}`);
    return found;
  }

  row(text: string): HTMLElement {
    const found = Array.from(this.element.querySelectorAll<HTMLElement>('tbody tr')).find(r => r.textContent?.includes(text));
    if (!found) throw new Error(`No row with "${text}" in: ${this.text}`);
    return found;
  }

  async click(label: string, within?: ParentNode): Promise<void> {
    this.button(label, within).click();
    await this.settle();
  }

  async type(label: string, value: string): Promise<void> {
    const found = Array.from(this.element.querySelectorAll('label'))
      .find(l => l.textContent?.trim().startsWith(label))?.querySelector('input');
    if (!found) throw new Error(`No field "${label}" in: ${this.text}`);
    found.value = value;
    found.dispatchEvent(new Event('input', { bubbles: true }));
    found.dispatchEvent(new Event('blur'));
    await this.settle();
  }

  /** The one waiting request that ends with this path. */
  request(method: string, path: string): TestRequest {
    return this.http.expectOne(r => r.method === method && r.url.endsWith(path));
  }

  expectNoRequest(path: string): void {
    this.http.expectNone(r => r.url.endsWith(path));
  }

  async answer(request: TestRequest, body: Parameters<TestRequest['flush']>[0], status = 200): Promise<void> {
    request.flush(body, { status, statusText: String(status), headers: new HttpHeaders() });
    await this.settle();
  }

  async refuse(request: TestRequest, status: number, detail: string): Promise<void> {
    await this.answer(request, { status, detail }, status);
  }

  /** Pending promises (form submission, dialog answers) and the change detection after them. */
  async settle(): Promise<void> {
    for (let i = 0; i < 3; i++) {
      await new Promise(resolve => setTimeout(resolve));
      this.fixture.detectChanges();
    }
  }
}
