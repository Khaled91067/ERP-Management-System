export type UserRole =
  | 'Administrator'
  | 'Sales'
  | 'Purchasing'
  | 'Warehouse'
  | 'Finance'
  | 'HR'
  | string;

export interface User {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  fullName?: string;
  role: UserRole;
  roles?: string[];
  permissions: string[];
  isActive: boolean;
}
