import { User } from './user.model';

export interface AuthUserProfile {
  id: number | string;
  fullName: string;
  email: string;
  isActive: boolean;
  roles: string[];
  permissions: string[];
}

export interface AuthResponse {
  accessToken?: string;
  user?: AuthUserProfile | User;
}

export interface AuthState {
  user: User | null;
  token: string | null;
  isAuthenticated: boolean;
}
