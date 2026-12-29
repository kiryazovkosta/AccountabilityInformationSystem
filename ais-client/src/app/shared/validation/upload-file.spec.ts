import { MAX_UPLOAD_BYTES, PHOTO, RECEIPT, uploadFileError } from './upload-file';

function file(name: string, type: string, size = 10): File {
  return new File([new Uint8Array(size)], name, { type });
}

describe('uploadFileError (AIS-057)', () => {
  it.each([
    ['photo.jpg', 'image/jpeg'],
    ['PHOTO.JPEG', 'image/jpeg'],
    ['photo.png', 'image/png'],
  ])('accepts %s everywhere', (name, type) => {
    expect(uploadFileError(file(name, type), PHOTO)).toBeNull();
    expect(uploadFileError(file(name, type), RECEIPT)).toBeNull();
  });

  it('accepts a PDF only as a receipt', () => {
    const pdf = file('receipt.pdf', 'application/pdf');
    expect(uploadFileError(pdf, RECEIPT)).toBeNull();
    expect(uploadFileError(pdf, PHOTO)).toBe('The file must be JPG or PNG.');
  });

  it.each([
    ['photo.heic', 'image/heic'],
    ['photo.gif', 'image/gif'],
    ['photo.webp', 'image/webp'],
    ['photo.jpg', 'text/html'],
    ['page.html', 'image/jpeg'],
    ['photo', ''],
  ])('refuses %s (%s), as the API does', (name, type) => {
    expect(uploadFileError(file(name, type), RECEIPT)).toBe('The file must be JPG, PNG or PDF.');
  });

  it('checks the size', () => {
    expect(uploadFileError(file('a.jpg', 'image/jpeg', MAX_UPLOAD_BYTES), PHOTO)).toBeNull();
    expect(uploadFileError(file('a.jpg', 'image/jpeg', 3 * 1024 * 1024), PHOTO)).toBe('The file is 3.0 MB. The limit is 2 MB.');
    expect(uploadFileError(file('a.jpg', 'image/jpeg', 0), PHOTO)).toBe('The file is empty.');
  });

  it('accepts no file, because files are optional', () => {
    expect(uploadFileError(null, PHOTO)).toBeNull();
  });
});
