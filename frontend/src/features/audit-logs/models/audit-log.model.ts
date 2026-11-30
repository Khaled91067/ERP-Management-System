export type AuditAction = 'Created' | 'Updated' | 'SoftDeleted' | 'Deleted';

export interface AuditLog {
  id: number;
  actorId: string | null;
  actorName: string;
  action: AuditAction | string;
  entityType: string;
  entityId: string;
  changesJson: string;
  occurredAt: string;
}

export interface AuditLogQueryParams {
  actor?: string;
  entityType?: string;
  entityId?: string;
  action?: string;
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}

export interface AuditFieldChange {
  field: string;
  oldValue: string;
  newValue: string;
  hasOld: boolean;
  hasNew: boolean;
}
