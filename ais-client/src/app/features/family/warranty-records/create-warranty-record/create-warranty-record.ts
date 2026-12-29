import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { form, FormField, schema, FormRoot, required, FieldTree, min, max } from '@angular/forms/signals';
import { FormError } from '../../../../shared/form-error/form-error';
import { HttpErrorService } from '../../../../core/http/http-error.service';
import { WarrantyRecordsService } from '../services/warranty-records.service';
import { WarrantyBrandsService } from '../../warranty-brands/services/warranty-brands.service';
import { CreateWarrantyRecordRequest } from '../models/create-warranty-record.request';

const initialState: CreateWarrantyRecordRequest = {
  warrantyBrandId: '',
  model: '',
  purchaseDate: '',
  duration: 0,
  receipt: undefined,
  frontImage: undefined,
  backImage: undefined,
};

/** Same limit as the API (AIS-010): 50 years. */
export const MAX_DURATION_MONTHS = 600;

export const createWarrantyRecordSchema = schema<CreateWarrantyRecordRequest>((path) => {
  required(path.warrantyBrandId, { message: 'Brand is required.' });
  required(path.model, { message: 'Model is required.' });
  required(path.purchaseDate, { message: 'Purchase date is required.' });
  min(path.duration, 1, { message: 'Duration must be at least 1 month.' });
  max(path.duration, MAX_DURATION_MONTHS, { message: `Duration must not exceed ${MAX_DURATION_MONTHS} months.` });
});

@Component({
  selector: 'app-create-warranty-record',
  standalone: true,
  imports: [FormField, FormRoot, FormError],
  templateUrl: './create-warranty-record.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CreateWarrantyRecord {
  readonly #service = inject(WarrantyRecordsService);
  readonly #router = inject(Router);
  readonly #warrantyBrandsService = inject(WarrantyBrandsService);
  protected readonly httpErrorService = inject(HttpErrorService);

  protected readonly warrantyBrands = this.#warrantyBrandsService.warrantyBrands;

  protected readonly formData = signal<CreateWarrantyRecordRequest>(initialState);

  protected readonly warrantyForm = form(
    this.formData,
    createWarrantyRecordSchema,
    {
      submission: {
        action: async () => {
          this.httpErrorService.clear();
          try {
            await firstValueFrom(this.#service.create(this.warrantyForm().value()));
            this.#service.warrantyRecords.reload();
            await this.#router.navigate(['/family/warranties']);
          } catch {
            // interceptor handles error display
          }
        }
      }
    }
  );

  protected onFileChange(event: Event, field: 'receipt' | 'frontImage' | 'backImage'): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;

    this.formData.update(prev => ({ ...prev, [field]: file }));
  }

  protected ariaInvalidState(field: FieldTree<unknown>): boolean | undefined {
    return field().touched() && !field().pending()
      ? field().errors().length > 0
      : undefined;
  }
}
