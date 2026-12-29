import { HttpHandlerFn, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { environment } from '../../../environments/environment';

const UNSAFE_HTTP_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE']);
const CSRF_COOKIE_NAME = 'XSRF-TOKEN';
const CSRF_HEADER_NAME = 'X-XSRF-TOKEN';

/**
 * Sends cookies (withCredentials) and the XSRF token only to the API. A request to any other
 * origin goes out unchanged, so the session cookies and the token never leak to a third party.
 */
export const csrfInterceptor: HttpInterceptorFn = (request: HttpRequest<unknown>, next: HttpHandlerFn) => {
  if (!isApiRequest(request.url)) {
    return next(request);
  }

  let modifiedRequest = request.clone({ withCredentials: true });

  if (!UNSAFE_HTTP_METHODS.has(request.method.toUpperCase())) {
    return next(modifiedRequest);
  }

  const csrfToken = readCookie(CSRF_COOKIE_NAME);
  if (!csrfToken) {
    return next(modifiedRequest);
  }

  modifiedRequest = modifiedRequest.clone({
    setHeaders: {
      [CSRF_HEADER_NAME]: csrfToken
    }
  });

  return next(modifiedRequest);
};

function isApiRequest(url: string): boolean {
  const api = new URL(environment.apiBaseUrl, document.baseURI);
  const target = new URL(url, document.baseURI);
  return target.origin === api.origin && target.pathname.startsWith(api.pathname);
}

function readCookie(name: string): string | null {
  const cookiePrefix = `${name}=`;
  const cookies = document.cookie.split(';');

  for (const cookie of cookies) {
    const normalizedCookie = cookie.trim();
    if (normalizedCookie.startsWith(cookiePrefix)) {
      return decodeURIComponent(normalizedCookie.substring(cookiePrefix.length));
    }
  }

  return null;
}
