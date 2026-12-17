// Kiểu dữ liệu trang quản trị, theo contract v1.1 mục 4, 6 và 7.

export interface Department {
  code: string;
  name: string;
}

export type UserStatus = 'active' | 'disabled' | 'locked';

export interface RoleRef {
  id: string;
  name: string;
}

export interface UserSummary {
  id: string;
  userName: string;
  fullName: string;
  department: Department | null;
  roles: RoleRef[];
  status: UserStatus;
  mustChangePassword: boolean;
  lastLoginAt: string | null;
  /** Contract mục 6: gửi lại khi PUT để server phát hiện người khác vừa sửa. Backend cũ chưa có. */
  concurrencyStamp?: string;
}

export interface CreateUserRequest {
  userName: string;
  fullName: string;
  departmentCode: string | null;
  roleIds: string[];
}

export type UpdateUserRequest = Omit<CreateUserRequest, 'userName'> & { concurrencyStamp?: string };

export interface CreateUserResponse {
  user: UserSummary;
  temporaryPassword: string;
}

export interface Role {
  id: string;
  name: string;
  description: string | null;
  permissions: string[];
  userCount: number;
  system: boolean;
  concurrencyStamp?: string;
}

export interface RoleRequest {
  name: string;
  description: string;
  permissions: string[];
  concurrencyStamp?: string;
}

export interface AuditEntry {
  at: string;
  userName: string;
  action: string;
  detail: string;
  ip: string | null;
}

export interface AuditPage {
  items: AuditEntry[];
  total: number;
}

export interface AuditQuery {
  from: string;
  to: string;
  user: string;
  action: string;
  page: number;
  pageSize: number;
}

export type AdminArea = 'users' | 'roles' | 'audit';

/** Phần của MeDto mà trang quản trị cần. */
export interface MeLite {
  userName: string;
  admin: AdminArea[];
  /** Tên các vai trò của người đang đăng nhập (MeDto.roles). */
  roles?: string[];
}

/** Vai trò có quyền quản trị: gán, gỡ hoặc sửa nó cần người thao tác giữ vai trò hệ thống (contract mục 6). */
export function hasAdminPerm(perms: readonly string[]): boolean {
  return perms.some(p => p.startsWith('admin:'));
}

/** Người đang đăng nhập có giữ vai trò hệ thống không; chưa đủ dữ liệu thì coi là không (an toàn hơn). */
export function actorIsSystem(me: MeLite | undefined, roles: readonly Role[]): boolean {
  if (!me?.roles) return false;
  const system = new Set(roles.filter(r => r.system).map(r => r.name));
  return me.roles.some(n => system.has(n));
}

// ----- Quyền (contract mục 4) -----
export const PERM = {
  throughput: 'tab:throughput',
  operations: 'tab:operations',
  finance: 'tab:finance',
  workforceAll: 'tab:workforce:all',
  workforceOwn: 'tab:workforce:own',
  adminUsers: 'admin:users',
  adminRoles: 'admin:roles',
  adminAudit: 'admin:audit',
  dataSync: 'data:sync',
} as const;

export interface PermissionInfo {
  code: string;
  group: 'Màn hình' | 'Nhân sự & Lương' | 'Quản trị' | 'Dữ liệu';
  name: string;
}

export const PERMISSIONS: PermissionInfo[] = [
  { code: PERM.throughput, group: 'Màn hình', name: 'Sản lượng' },
  { code: PERM.operations, group: 'Màn hình', name: 'Hiệu suất khai thác' },
  { code: PERM.finance, group: 'Màn hình', name: 'Tài chính' },
  { code: PERM.workforceAll, group: 'Nhân sự & Lương', name: 'Tất cả phòng ban' },
  { code: PERM.workforceOwn, group: 'Nhân sự & Lương', name: 'Chỉ phòng mình' },
  { code: PERM.adminUsers, group: 'Quản trị', name: 'Quản lý tài khoản' },
  { code: PERM.adminRoles, group: 'Quản trị', name: 'Quản lý vai trò' },
  { code: PERM.adminAudit, group: 'Quản trị', name: 'Xem nhật ký' },
  // Contract v1.4 mục 4. Không phải quyền admin:*, nên không chịu luật vai trò hệ thống.
  { code: PERM.dataSync, group: 'Dữ liệu', name: 'Đồng bộ TOS, sửa kỳ ghi nhận' },
];

/** Quyền mà vai trò hệ thống luôn phải giữ (contract mục 6, `system_role`). */
export const SYSTEM_LOCKED: readonly string[] = [PERM.adminUsers, PERM.adminRoles];

/** Tóm tắt quyền của một vai trò bằng tên hiển thị, ví dụ "Sản lượng, Nhân sự & Lương: chỉ phòng mình". */
export function describePermissions(perms: readonly string[]): string {
  const has = (c: string) => perms.includes(c);
  const parts: string[] = PERMISSIONS.filter(p => p.group === 'Màn hình' && has(p.code)).map(p => p.name);
  if (has(PERM.workforceAll)) parts.push('Nhân sự & Lương: tất cả phòng');
  else if (has(PERM.workforceOwn)) parts.push('Nhân sự & Lương: chỉ phòng mình');
  const admin = PERMISSIONS.filter(p => p.group === 'Quản trị' && has(p.code)).map(p => p.name.toLowerCase());
  if (admin.length) parts.push(`Quản trị: ${admin.join(', ')}`);
  if (has(PERM.dataSync)) parts.push('Dữ liệu: đồng bộ TOS, sửa kỳ ghi nhận');
  return parts.length ? parts.join(' · ') : 'Chưa có quyền nào';
}

// ----- Nhật ký (contract mục 7) -----
export const AUDIT_LABELS: Record<string, string> = {
  'login.success': 'Đăng nhập',
  'login.failure': 'Đăng nhập thất bại',
  'login.locked': 'Tạm khoá do nhập sai',
  logout: 'Đăng xuất',
  'password.change': 'Đổi mật khẩu',
  'password.change_failed': 'Đổi mật khẩu thất bại',
  'user.create': 'Tạo tài khoản',
  'user.update': 'Sửa tài khoản',
  'user.reset_password': 'Đặt lại mật khẩu',
  'user.disable': 'Khoá tài khoản',
  'user.enable': 'Mở khoá tài khoản',
  'role.create': 'Tạo vai trò',
  'role.update': 'Sửa vai trò',
  'role.delete': 'Xoá vai trò',
  'view.workforce': 'Xem Nhân sự & Lương',
  'view.finance': 'Xem Tài chính',
  'sync.tos': 'Đồng bộ TOS',
  'vessel.period': 'Sửa kỳ ghi nhận chuyến tàu',
};
