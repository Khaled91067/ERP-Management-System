import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '@core/services/api.service';
import { PaginatedResult } from '@core/models/api-response.model';
import { AuditLog, AuditLogQueryParams } from './models/audit-log.model';

@Injectable({ providedIn: 'root' })
export class AuditLogsService {
  private readonly api = inject(ApiService);
  private readonly resource = 'audit-logs';

  getAuditLogs(params?: AuditLogQueryParams): Observable<PaginatedResult<AuditLog>> {
    return this.api.getAll<AuditLog>(this.resource, params as Record<string, unknown>);
  }
}
