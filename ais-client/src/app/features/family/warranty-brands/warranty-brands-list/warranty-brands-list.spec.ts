import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection, signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { WarrantyBrandsList } from './warranty-brands-list';
import { WarrantyBrandsService } from '../services/warranty-brands.service';
import { AuthService } from '../../../../core/auth/auth.service';
import { ConfirmDialogService } from '../../../../shared/confirm-dialog/confirm-dialog-service';

function render(admin: boolean, warranties: string[] = []): HTMLElement {
  const brands = {
    items: [{ id: 'wb_1', name: 'Acme', logo: null, warranties }],
  };
  TestBed.configureTestingModule({
    imports: [WarrantyBrandsList],
    providers: [
      provideZonelessChangeDetection(),
      provideRouter([]),
      { provide: AuthService, useValue: { isAdministrator: signal(admin) } },
      {
        provide: WarrantyBrandsService,
        useValue: {
          warrantyBrands: {
            value: signal(brands),
            isLoading: signal(false),
            error: signal(undefined),
            hasValue: () => true,
            status: signal('resolved'),
            reload: () => true,
          },
          delete: () => undefined,
        },
      },
      { provide: ConfirmDialogService, useValue: { confirm: async () => false } },
    ],
  });
  const fixture = TestBed.createComponent(WarrantyBrandsList);
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

function buttonLabels(element: HTMLElement): string[] {
  return Array.from(element.querySelectorAll('button')).map(button => button.textContent?.trim() ?? '');
}

describe('WarrantyBrandsList', () => {
  it('shows Delete to administrators', () => {
    expect(buttonLabels(render(true))).toContain('Delete');
  });

  it('hides Delete from other users, who may still view brands', () => {
    const labels = buttonLabels(render(false));
    expect(labels).not.toContain('Delete');
    expect(labels).toContain('View');
  });

  it('labels the warranties as the user\'s own and shows two of the same model', () => {
    const element = render(false, ['TV', 'TV']);
    const headers = Array.from(element.querySelectorAll('th')).map(th => th.textContent?.trim());
    expect(headers).toContain('My warranties');
    expect(element.querySelectorAll('.app-badge-item')).toHaveLength(2);
  });
});
