import { SchemaPath, validate } from '@angular/forms/signals';

interface UploadKind {
  /** For the file input's accept attribute. Naming JPEG also makes iPhones convert HEIC photos to it. */
  readonly accept: string;
  readonly extensions: readonly string[];
  readonly contentTypes: readonly string[];
  readonly label: string;
}

/** The same rules as the API (CreateWarrantyRecordRequestValidator). */
export const MAX_UPLOAD_BYTES = 2 * 1024 * 1024;

export const PHOTO: UploadKind = {
  accept: '.jpg,.jpeg,.png',
  extensions: ['.jpg', '.jpeg', '.png'],
  contentTypes: ['image/jpeg', 'image/png'],
  label: 'JPG or PNG',
};

export const RECEIPT: UploadKind = {
  accept: `${PHOTO.accept},.pdf`,
  extensions: [...PHOTO.extensions, '.pdf'],
  contentTypes: [...PHOTO.contentTypes, 'application/pdf'],
  label: 'JPG, PNG or PDF',
};

/** What is wrong with the file, or null. */
export function uploadFileError(file: File | null, kind: UploadKind): string | null {
  if (!file) {
    return null;
  }

  const name = file.name.toLowerCase();
  if (!kind.extensions.some(extension => name.endsWith(extension)) || !kind.contentTypes.includes(file.type)) {
    return `The file must be ${kind.label}.`;
  }

  if (file.size === 0) {
    return 'The file is empty.';
  }

  if (file.size > MAX_UPLOAD_BYTES) {
    return `The file is ${(file.size / 1024 / 1024).toFixed(1)} MB. The limit is 2 MB.`;
  }

  return null;
}

/** Stops the form from being sent with a file the API would refuse. */
export function uploadFile(path: SchemaPath<File | null>, kind: UploadKind): void {
  validate(path, ({ value }) => {
    const message = uploadFileError(value(), kind);
    return message ? { kind: 'uploadFile', message } : null;
  });
}
