// Kiểu dữ liệu trang quản trị, theo contract mục 4, 6 và 7 (quyền: v1.9; phòng ban, chức vụ, nhóm, cài đặt: v1.16 mục 18).

export interface Department {
  code: string;
  name: string;
  /** v1.16 mục 18.3: GET có cả phòng ngừng dùng. Thiếu (API cũ) coi như đang dùng. */
  active?: boolean;
  userCount?: number;
}

/** Chức vụ (v1.16 mục 18.4): cùng hình dạng với phòng ban, không mang quyền. */
export type Position = Department;

/** Phòng ban hoặc chức vụ trong danh mục (màn Phòng ban và chức vụ). */
export interface OrgItem {
  code: string;
  name: string;
  active: boolean;
  userCount: number;
}

export interface GroupMember {
  id: string;
  userName: string;
  fullName: string;
  status: UserStatus;
}

/** GroupDto, v1.16 mục 18.5. */
export interface Group {
  id: string;
  name: string;
  description: string | null;
  roles: RoleRef[];
  members: GroupMember[];
  concurrencyStamp?: string;
}

export interface GroupRequest {
  name: string;
  description: string;
  roleIds: string[];
  userIds: string[];
  concurrencyStamp?: string;
}

/** SecuritySettingsDto, v1.16 mục 18.1. */
export interface SecuritySettings {
  sessionMinutes: number;
  slidingSession: boolean;
  lockoutAttempts: number;
  lockoutMinutes: number;
  updatedAt: string | null;
  updatedBy: string | null;
  concurrencyStamp?: string;
}

export type LoginResult = 'success' | 'failure' | 'locked' | 'logout';

/** LoginHistoryDto, v1.16 mục 18.2. */
export interface LoginHistoryEntry {
  at: string;
  userName: string;
  result: LoginResult;
  ip: string | null;
  userAgent: string | null;
  detail: string | null;
}

export interface LoginHistoryPage {
  items: LoginHistoryEntry[];
  total: number;
  page: number;
  pageSize: number;
}

export interface LoginHistoryQuery {
  from: string;
  to: string;
  user: string;
  /** `success,failure`; rỗng = mọi kết quả. */
  result: string;
  page: number;
  pageSize: number;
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
  /** v1.16 mục 18.4. Thiếu (API cũ) coi như null. */
  position?: Department | null;
  /** v1.16 mục 18.5: chỉ đọc, thành viên sửa ở form nhóm. */
  groups?: RoleRef[];
}

export interface CreateUserRequest {
  userName: string;
  fullName: string;
  departmentCode: string | null;
  roleIds: string[];
  /** v1.16 mục 18.4: không gửi ở PUT là giữ nguyên chức vụ. */
  positionCode?: string | null;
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
  /** v1.16 mục 18.5: số nhóm đang gắn vai trò này. Thiếu (API cũ) coi như 0. */
  groupCount?: number;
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
  /** v1.16 mục 18.2; dòng cũ null. */
  userAgent?: string | null;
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

export type AdminArea = 'users' | 'groups' | 'roles' | 'org' | 'audit' | 'settings';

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

// ----- Quyền (contract v1.9 mục 4) -----
// Danh mục đầy đủ (cây module → báo cáo → thao tác) lấy từ `GET /api/admin/permissions` (permission-tree.ts).
// Ở đây chỉ còn các mã ngoài cây báo cáo mà giao diện cần gọi tên, và cách đọc một mã lá.
export const PERM = {
  scopeAll: 'hr.scope.all',
  scopeOwn: 'hr.scope.own',
  dataSync: 'data.sync',
  adminUsers: 'admin:users',
  adminRoles: 'admin:roles',
  adminAudit: 'admin:audit',
  adminSettings: 'admin:settings',
  adminOrg: 'admin:org',
  adminGroups: 'admin:groups',
} as const;

/** Quyền mà vai trò hệ thống luôn phải giữ (contract mục 6, `system_role`). */
export const SYSTEM_LOCKED: readonly string[] = [PERM.adminUsers, PERM.adminRoles];

/**
 * Tên module cho dòng tóm tắt ở trang tài khoản. Trang đó chỉ cần `admin:users`, không đọc được cây quyền (`admin:roles`),
 * nên tóm tắt dựng từ chính mã: `<module>.<báo cáo>.<thao tác>`. Module lạ ghi theo mã.
 */
const MODULE_NAMES: Record<string, string> = { container: 'Container', roro: 'RoRo', opc: 'Điều hành Container', opr: 'Điều hành Ô tô', gate: 'Quản lý vào ra', finance: 'Tài chính', hr: 'Nhân sự' };
const ADMIN_NAMES: Record<string, string> = {
  [PERM.adminUsers]: 'quản lý tài khoản',
  [PERM.adminRoles]: 'quản lý vai trò',
  [PERM.adminAudit]: 'xem nhật ký',
  [PERM.adminSettings]: 'cài đặt bảo mật',
  [PERM.adminOrg]: 'phòng ban và chức vụ',
  [PERM.adminGroups]: 'nhóm người dùng',
};

/** Mã lá báo cáo `<module>.<báo cáo>.<view|export>`; mã khác (phạm vi, đồng bộ, quản trị) trả null. */
export function parseLeaf(code: string): { module: string; report: string; action: 'view' | 'export' } | null {
  const m = /^([a-z]+)\.([a-z0-9_]+)\.(view|export)$/.exec(code);
  return m ? { module: m[1], report: m[2], action: m[3] as 'view' | 'export' } : null;
}

/** Tóm tắt quyền của một vai trò, ví dụ "Container: 12 báo cáo · Nhân sự (chỉ phòng mình): 3 báo cáo · Dữ liệu: đồng bộ". */
export function describePermissions(perms: readonly string[]): string {
  const views = new Map<string, Set<string>>();
  const exports = new Map<string, number>();
  for (const c of perms) {
    const leaf = parseLeaf(c);
    if (!leaf) continue;
    if (leaf.action === 'view') views.set(leaf.module, (views.get(leaf.module) ?? new Set()).add(leaf.report));
    else exports.set(leaf.module, (exports.get(leaf.module) ?? 0) + 1);
  }
  const parts: string[] = [];
  for (const [mod, reports] of views) {
    let name = MODULE_NAMES[mod] ?? mod;
    if (mod === 'hr') name += perms.includes(PERM.scopeAll) ? ' (mọi phòng)' : perms.includes(PERM.scopeOwn) ? ' (chỉ phòng mình)' : ' (chưa chọn phạm vi)';
    parts.push(`${name}: ${reports.size} báo cáo${exports.get(mod) ? '' : ', chỉ xem'}`);
  }
  const admin = Object.keys(ADMIN_NAMES).filter(c => perms.includes(c)).map(c => ADMIN_NAMES[c]);
  if (admin.length) parts.push(`Quản trị: ${admin.join(', ')}`);
  if (perms.includes(PERM.dataSync)) parts.push('Dữ liệu: đồng bộ TOS, sửa kỳ ghi nhận');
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
  'sync.schedule': 'Sửa lịch đồng bộ tự động',
  // v1.16 mục 18.6
  'settings.update': 'Sửa cài đặt bảo mật',
  'department.create': 'Thêm phòng ban',
  'department.update': 'Sửa phòng ban',
  'position.create': 'Thêm chức vụ',
  'position.update': 'Sửa chức vụ',
  'group.create': 'Thêm nhóm',
  'group.update': 'Sửa nhóm',
  'group.delete': 'Xoá nhóm',
};

/** `result` của lịch sử đăng nhập (v1.16 mục 18.2), cùng nhãn với nhật ký. */
export const LOGIN_RESULT_LABELS: Record<LoginResult, string> = {
  success: 'Đăng nhập',
  failure: 'Đăng nhập thất bại',
  locked: 'Tạm khoá do nhập sai',
  logout: 'Đăng xuất',
};
