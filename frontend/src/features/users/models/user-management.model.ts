export interface UserDto {
  id: number;
  firstName: string;
  lastName: string;
  email: string;
  roleId: number;
  roleName: string;
}

export interface CreateUserRequest {
  firstName: string;
  lastName: string;
  email: string;
  password?: string;
  roleId: number;
}

export interface ChangeRoleDto {
  roleId: number;
}
