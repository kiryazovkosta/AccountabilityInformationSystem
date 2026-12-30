import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { finalize } from 'rxjs';
import { ServerStatusService } from '../server-status/server-status.service';

/** Reports requests that take long. File uploads are left out: they are slow for another reason. */
export const slowRequestInterceptor: HttpInterceptorFn = (req, next) => {
  if (req.body instanceof FormData) {
    return next(req);
  }
  return next(req).pipe(finalize(inject(ServerStatusService).track()));
};
