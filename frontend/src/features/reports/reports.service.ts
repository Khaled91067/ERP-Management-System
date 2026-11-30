import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { APP_CONFIG } from '@core/config/app-config.token';
import {
  InventoryReport,
  InvoicesReport,
  ReportType,
  SalesGroupBy,
  SalesReport
} from './models/report.model';

@Injectable({ providedIn: 'root' })
export class ReportsService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(APP_CONFIG);

  private buildParams(raw: Record<string, string | number | boolean | null | undefined>): HttpParams {
    let params = new HttpParams();
    Object.entries(raw).forEach(([key, value]) => {
      if (value !== undefined && value !== null && value !== '') {
        params = params.set(key, String(value));
      }
    });
    return params;
  }

  getSalesReport(params: { from?: string; to?: string; groupBy?: SalesGroupBy }): Observable<SalesReport> {
    return this.http.get<SalesReport>(`${this.config.apiUrl}/reports/sales`, {
      params: this.buildParams(params)
    });
  }

  getInventoryReport(params: { categoryId?: number | null; lowStockOnly?: boolean }): Observable<InventoryReport> {
    return this.http.get<InventoryReport>(`${this.config.apiUrl}/reports/inventory`, {
      params: this.buildParams(params)
    });
  }

  getInvoicesReport(params: { from?: string; to?: string; status?: string | null }): Observable<InvoicesReport> {
    return this.http.get<InvoicesReport>(`${this.config.apiUrl}/reports/invoices`, {
      params: this.buildParams(params)
    });
  }

  exportCsv(
    reportType: ReportType,
    params: Record<string, string | number | boolean | null | undefined>
  ): Observable<Blob> {
    return this.http.get(`${this.config.apiUrl}/reports/${reportType}/export`, {
      params: this.buildParams(params),
      responseType: 'blob'
    });
  }
}
