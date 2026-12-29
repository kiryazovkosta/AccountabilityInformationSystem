import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { form, FormField, schema, FormRoot, required, FieldTree, min, max } from '@angular/forms/signals';
import { FormError } from '../../../../shared/form-error/form-error';
import { PHOTO, RECEIPT, uploadFile } from '../../../../shared/validation/upload-file';
import { HttpErrorService } from '../../../../core/http/http-error.service';
import { WarrantyRecordsService } from '../services/warranty-records.service';
import { WarrantyBrandsService } from '../../warranty-brands/services/warranty-brands.service';
import { CreateWarrantyRecordRequest } from '../models/create-warranty-record.request';

/** A form field cannot be undefined, so a file that is not chosen is null here. */
export interface WarrantyRecordForm {
  warrantyBrandId: string;
  model: string;
  purchaseDate: string;
  duration: number;
  receipt: File | null;
  frontImage: File | null;
  backImage: File | null;
}

const initialState: WarrantyRecordForm = {
  warrantyBrandId: '',
  model: '',
  purchaseDate: '',
  duration: 0,
  receipt: null,
  frontImage: null,
  backImage: null,
};

/** Same limit as the API (AIS-010): 50 years. */
export const MAX_DURATION_MONTHS = 600;

export const createWarrantyRecordSchema = schema<WarrantyRecordForm>((path) => {
  required(path.warrantyBrandId, { message: 'Brand is required.' });
  required(path.model, { message: 'Model is required.' });
  required(path.purchaseDate, { message: 'Purchase date is required.' });
  min(path.duration, 1, { message: 'Duration must be at least 1 month.' });
  max(path.duration, MAX_DURATION_MONTHS, { message: `Duration must not exceed ${MAX_DURATION_MONTHS} months.` });
  uploadFile(path.receipt, RECEIPT);
  uploadFile(path.frontImage, PHOTO);
  uploadFile(path.backImage, PHOTO);
});

function toRequest(value: WarrantyRecordForm): CreateWarrantyRecordRequest {
  return {
    ...value,
    receipt: value.receipt ?? undefined,
    frontImage: value.frontImage ?? undefined,
    backImage: value.backImage ?? undefined,
  };
}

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

  protected readonly receiptAccept = RECEIPT.accept;
  protected readonly photoAccept = PHOTO.accept;

  protected readonly warrantyBrands = this.#warrantyBrandsService.warrantyBrands;

  protected readonly formData = signal<WarrantyRecordForm>(initialState);

  protected readonly warrantyForm = form(
    this.formData,
    createWarrantyRecordSchema,
    {
      submission: {
        action: async () => {
          this.httpErrorService.clear();
          try {
            await firstValueFrom(this.#service.create(toRequest(this.warrantyForm().value())));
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

    // Without a file the user cleared the input, so the earlier choice must go too.
    this.formData.update(prev => ({ ...prev, [field]: input.files?.[0] ?? null }));
    this.warrantyForm[field]().markAsTouched();
  }

  protected ariaInvalidState(field: FieldTree<unknown>): boolean | undefined {
    return field().touched() && !field().pending()
      ? field().errors().length > 0
      : undefined;
  }
}
