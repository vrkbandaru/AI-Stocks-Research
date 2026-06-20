import { HttpInterceptorFn } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';
import { inject } from '@angular/core';
import { Router } from '@angular/router';

export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  return next(req).pipe(
    catchError(err => {
      if (err.status === 401) router.navigate(['/login']);
      const message = err.error?.error || err.message || 'An unexpected error occurred';
      console.error(`HTTP Error ${err.status}: ${message}`);
      return throwError(() => new Error(message));
    })
  );
};
