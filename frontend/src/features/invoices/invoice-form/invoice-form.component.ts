import { Component, inject, OnInit, signal } from '@angular/core';
import { FormArray, FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatInputModule } from '@angular/material/input';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatCardModule } from '@angular/material/card';
import { MatSelectModule } from '@angular/material/select';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatNativeDateModule } from '@angular/material/core';
import { MatIconModule } from '@angular/material/icon';

import { InvoicesService } from '../invoices.service';
import { CustomersService } from '@features/customers/customers.service';
import { Customer } from '@features/customers/models/customer.model';
import { AuthService } from '@core/auth/auth.service';
import { PERMISSIONS } from '@core/auth/permissions';
import { FormValidationService } from '@core/errors/form-validation.service';
import { TranslationService } from '@core/i18n/translation.service';
import { NotificationService } from '@core/services/notification.service';
import { PageHeaderComponent } from '@shared/components/page-header/page-header.component';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { LocaleCurrencyPipe, toDateOnlyIsoString } from '@shared/pipes/localized-formatting.pipes';

@Component({
  selector: 'app-invoice-form',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatInputModule,
    MatFormFieldModule,
    MatCardModule,
    MatSelectModule,
    MatDatepickerModule,
    MatNativeDateModule,
    MatIconModule,
    PageHeaderComponent,
    TranslatePipe,
    LocaleCurrencyPipe
  ],
  templateUrl: './invoice-form.component.html',
  styleUrl: './invoice-form.component.scss'
})
export class InvoiceFormComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly invoicesService = inject(InvoicesService);
  private readonly customersService = inject(CustomersService);
  private readonly authService = inject(AuthService);
  private readonly notification = inject(NotificationService);
  private readonly formValidation = inject(FormValidationService);
  private readonly i18n = inject(TranslationService);
  readonly router = inject(Router);

  readonly isSaving = signal(false);
  readonly availableCustomers = signal<Customer[]>([]);

  readonly invoiceForm = this.fb.nonNullable.group({
    customerId: [null as number | null, Validators.required],
    dueDate: [new Date(Date.now() + 30 * 24 * 60 * 60 * 1000), Validators.required],
    lines: this.fb.array([this.createLineFormGroup()])
  });

  get lines() {
    return this.invoiceForm.get('lines') as FormArray;
  }

  ngOnInit(): void {
    this.loadCustomers();
  }

  private loadCustomers(): void {
    if (!this.authService.hasPermission(PERMISSIONS.Customers.Read)) {
      return;
    }
    this.customersService.getCustomers({ page: 1, pageSize: 100 }).subscribe({
      next: (res) => this.availableCustomers.set(res.items)
    });
  }

  private createLineFormGroup(): FormGroup {
    return this.fb.group({
      description: ['', Validators.required],
      quantity: [1, [Validators.required, Validators.min(1)]],
      unitPrice: [0, [Validators.required, Validators.min(0)]],
      taxRate: [0, [Validators.min(0), Validators.max(100)]]
    });
  }

  addLine(): void {
    this.lines.push(this.createLineFormGroup());
  }

  removeLine(index: number): void {
    if (this.lines.length > 1) {
      this.lines.removeAt(index);
    }
  }

  calculateLineTotal(index: number): number {
    const line = this.lines.at(index);
    const qty = line.get('quantity')?.value || 0;
    const price = line.get('unitPrice')?.value || 0;
    const tax = line.get('taxRate')?.value || 0;

    const subtotal = qty * price;
    return subtotal + (subtotal * (tax / 100));
  }

  calculateOrderTotal(): number {
    return this.lines.controls.reduce((total, _, i) => total + this.calculateLineTotal(i), 0);
  }

  onSubmit(): void {
    this.formValidation.prepareFormForSubmission(this.invoiceForm);
    if (this.invoiceForm.invalid) return;

    this.isSaving.set(true);
    const formValue = this.invoiceForm.getRawValue();

    const dueDate = toDateOnlyIsoString(formValue.dueDate);

    const requestData = {
      customerId: formValue.customerId as number,
      dueDate,
      lines: this.lines.controls.map(control => ({
        description: String(control.get('description')?.value ?? ''),
        quantity: Number(control.get('quantity')?.value ?? 0),
        unitPrice: Number(control.get('unitPrice')?.value ?? 0),
        taxRate: Number(control.get('taxRate')?.value ?? 0)
      }))
    };

    this.invoicesService.createInvoice(requestData).subscribe({
      next: () => {
        this.notification.success(this.i18n.translate('invoices.createdSuccess'));
        this.router.navigate(['/admin/invoices']);
      },
      error: () => {
        this.isSaving.set(false);
      }
    });
  }
}
