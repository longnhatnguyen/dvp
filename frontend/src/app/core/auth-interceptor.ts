import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { AuthService } from './auth';
import { toProblem } from './auth-rules';

/**
 * Không chuyển sang trang đăng nhập khi các API này trả 401: login báo sai mật khẩu, me báo chưa đăng nhập,
 * logout tự về trang đăng nhập.
 */
const SESSION_EXEMPT = new Set(['/api/auth/login', '/api/auth/me', '/api/auth/logout']);

/** Contract mục 10: 401 về trang đăng nhập, 403 `must_change_password` sang đổi mật khẩu, 403 khác nạp lại quyền. */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  return next(req).pipe(
    catchError((err: unknown) => {
      if (err instanceof HttpErrorResponse && req.url.startsWith('/api/')) {
        const path = req.url.split('?', 1)[0];
        if (err.status === 401 && !SESSION_EXEMPT.has(path)) auth.sessionExpired();
        else if (err.status === 403) {
          if (toProblem(err).code === 'must_change_password') void auth.mustChange();
          else void auth.forbidden();
        }
      }
      return throwError(() => err);
    }),
  );
};
