import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { ErrorHandlingService } from '@core/errors/error-handling.service';

/**
 * Centralized HTTP error interceptor.
 * Normalizes backend error responses (ProblemDetails, ValidationProblemDetails, etc.),
 * maps field validation errors when a form is active, and triggers translated user notifications.
 */
export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const errorHandlingService = inject(ErrorHandlingService);

  return next(req).pipe(
    catchError((error: HttpErrorResponse) => {
      errorHandlingService.handleHttpError(error, req);
      return throwError(() => error);
    })
  );
};
