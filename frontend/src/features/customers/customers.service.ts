import { Injectable, inject } from '@angular/core';
import { ApiService } from '@core/services/api.service';
import { Observable } from 'rxjs';
import { CreatedIdResponse, PaginatedResult } from '@core/models/api-response.model';
import { PaginationParams } from '@core/models/pagination.model';
import { Customer } from './models/customer.model';

@Injectable({
  providedIn: 'root'
})
export class CustomersService {
  private readonly apiService = inject(ApiService);
  private readonly endpoint = 'customers';

  getCustomers(params?: PaginationParams): Observable<PaginatedResult<Customer>> {
    return this.apiService.getAll<Customer>(this.endpoint, params);
  }

  getCustomer(id: number): Observable<Customer> {
    return this.apiService.getById<Customer>(this.endpoint, id);
  }

  createCustomer(data: Partial<Customer>): Observable<CreatedIdResponse> {
    return this.apiService.create<Partial<Customer>, CreatedIdResponse>(this.endpoint, data);
  }

  updateCustomer(id: number, data: Partial<Customer>): Observable<void> {
    return this.apiService.update<Partial<Customer>, void>(this.endpoint, id, data);
  }

  deleteCustomer(id: number): Observable<void> {
    return this.apiService.delete<void>(this.endpoint, id);
  }
}
