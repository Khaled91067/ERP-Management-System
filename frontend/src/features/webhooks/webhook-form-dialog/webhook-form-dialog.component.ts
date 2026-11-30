import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { TranslatePipe } from '@shared/pipes/translate.pipe';
import { WEBHOOK_EVENTS, WebhookEndpoint } from '../models/webhook.model';

export interface WebhookFormDialogData {
  endpoint?: WebhookEndpoint;
}

export interface WebhookFormDialogResult {
  url: string;
  description: string | null;
  eventTypes: string[];
  isEnabled: boolean;
  rowVersion: string | null;
}

@Component({
  selector: 'app-webhook-form-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatInputModule,
    MatSlideToggleModule,
    TranslatePipe
  ],
  template: `
    <h2 mat-dialog-title>
      {{ (isEdit ? 'webhooks.editEndpoint' : 'webhooks.addEndpoint') | translate }}
    </h2>

    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content class="webhook-form-content">
        <mat-form-field appearance="outline" class="full-width">
          <mat-label>{{ 'webhooks.url' | translate }}</mat-label>
          <input
            matInput
            formControlName="url"
            [placeholder]="'webhooks.urlPlaceholder' | translate"
            type="url"
            autocomplete="off" />
          @if (form.controls.url.hasError('required') && form.controls.url.touched) {
            <mat-error>{{ 'validation.required' | translate }}</mat-error>
          }
          @if (form.controls.url.hasError('pattern') && form.controls.url.touched) {
            <mat-error>{{ 'validation.invalidValue' | translate }}</mat-error>
          }
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>{{ 'webhooks.description' | translate }}</mat-label>
          <input
            matInput
            formControlName="description"
            [placeholder]="'webhooks.descriptionPlaceholder' | translate"
            maxlength="500" />
        </mat-form-field>

        <div class="events-section">
          <div class="section-label">{{ 'webhooks.events' | translate }} *</div>
          <div class="events-grid">
            @for (event of availableEvents; track event) {
              <mat-checkbox
                [checked]="isEventSelected(event)"
                (change)="toggleEvent(event, $event.checked)">
                <span class="event-label">{{ ('webhooks.eventLabels.' + event) | translate }}</span>
                <span class="event-code">{{ event }}</span>
              </mat-checkbox>
            }
          </div>
          @if (eventsError()) {
            <div class="events-error">{{ 'webhooks.eventsRequired' | translate }}</div>
          }
        </div>

        <div class="toggle-row">
          <mat-slide-toggle formControlName="isEnabled" color="primary">
            {{ 'webhooks.enabled' | translate }}
          </mat-slide-toggle>
        </div>
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-button type="button" (click)="dialogRef.close()">
          {{ 'common.cancel' | translate }}
        </button>
        <button mat-flat-button color="primary" type="submit">
          {{ 'common.confirm' | translate }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: [`
    .webhook-form-content {
      display: flex;
      flex-direction: column;
      gap: 14px;
      width: 100%;
      min-width: 0;
      max-width: 100%;
      padding-top: 8px;
    }
    .full-width {
      width: 100%;
    }
    .events-section {
      display: flex;
      flex-direction: column;
      gap: 8px;
    }
    .section-label {
      font-size: 0.875rem;
      font-weight: 500;
    }
    .events-grid {
      display: flex;
      flex-direction: column;
      gap: 6px;
      padding: 10px 12px;
      border: 1px solid var(--border-color, #e2e8f0);
      border-radius: 8px;
    }
    .event-label {
      margin-inline-end: 8px;
      font-weight: 500;
    }
    .event-code {
      font-family: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace;
      font-size: 0.78rem;
      color: var(--text-secondary, #64748b);
    }
    .events-error {
      color: #dc2626;
      font-size: 0.78rem;
    }
    .toggle-row {
      padding-top: 4px;
    }
  `]
})
export class WebhookFormDialogComponent {
  readonly dialogRef = inject(MatDialogRef<WebhookFormDialogComponent, WebhookFormDialogResult>);
  readonly data = inject<WebhookFormDialogData>(MAT_DIALOG_DATA);
  private readonly fb = inject(FormBuilder);

  readonly isEdit = !!this.data?.endpoint;
  readonly availableEvents = WEBHOOK_EVENTS;
  readonly selectedEvents = signal<string[]>(
    this.data?.endpoint?.eventTypes?.length ? [...this.data.endpoint.eventTypes] : ['order.created']
  );
  readonly eventsError = signal(false);

  readonly form = this.fb.nonNullable.group({
    url: [
      this.data?.endpoint?.url ?? '',
      [Validators.required, Validators.maxLength(2048), Validators.pattern(/^https?:\/\/.+/i)]
    ],
    description: [this.data?.endpoint?.description ?? '', [Validators.maxLength(500)]],
    isEnabled: [this.data?.endpoint?.isEnabled ?? true]
  });

  isEventSelected(event: string): boolean {
    return this.selectedEvents().includes(event);
  }

  toggleEvent(event: string, checked: boolean): void {
    this.selectedEvents.update(list => {
      if (checked) {
        return list.includes(event) ? list : [...list, event];
      }
      return list.filter(item => item !== event);
    });
    if (this.selectedEvents().length > 0) {
      this.eventsError.set(false);
    }
  }

  submit(): void {
    this.form.markAllAsTouched();
    const events = this.selectedEvents();
    if (events.length === 0) {
      this.eventsError.set(true);
    }
    if (this.form.invalid || events.length === 0) {
      return;
    }

    const raw = this.form.getRawValue();
    this.dialogRef.close({
      url: raw.url.trim(),
      description: raw.description.trim() || null,
      eventTypes: events,
      isEnabled: raw.isEnabled,
      rowVersion: this.data?.endpoint?.rowVersion ?? null
    });
  }
}
