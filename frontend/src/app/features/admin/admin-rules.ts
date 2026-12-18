// Luật thuần của trang quản trị (contract mục 6), tách khỏi component để có spec chạy bằng esbuild + node:test.
// Chỉ import kiểu và hàm thuần, không import Angular.
import { Department, Group, Role, UserSummary, hasAdminPerm } from './admin.models';
import { RoleLike, permissionsOf } from './visibility';

type UserContent = Pick<UserSummary, 'fullName' | 'department' | 'roles' | 'position'>;
type RoleContent = Pick<Role, 'name' | 'description' | 'permissions'>;

/** Quyền của bản đang lưu của một tài khoản (hợp quyền các vai trò nó giữ). */
export function savedUserPermissions(user: Pick<UserSummary, 'roles'>, roles: readonly RoleLike[]): string[] {
  return [...permissionsOf(user.roles.map(r => r.id), roles)];
}

/**
 * Thao tác lên tài khoản hoặc vai trò này phải ở dạng chỉ đọc: đích đang giữ quyền `admin:*` mà người thao tác
 * không giữ vai trò hệ thống (server trả 403 forbidden). `targetPerms` là quyền của bản đang lưu, không phải bản đang sửa.
 */
export function adminTargetReadOnly(targetPerms: readonly string[], actorSystem: boolean): boolean {
  return !actorSystem && hasAdminPerm(targetPerms);
}

/** Lý do hiện cạnh thao tác bị khoá theo `adminTargetReadOnly`. */
export const ADMIN_TARGET_REASON = {
  user: 'Tài khoản này có quyền quản trị: chỉ người giữ vai trò hệ thống mới sửa, khoá hoặc đặt lại mật khẩu được.',
  role: 'Vai trò này có quyền quản trị: chỉ người giữ vai trò hệ thống mới sửa hoặc xoá được.',
} as const;

const sortedKey = (xs: readonly string[]) => [...xs].sort().join('\n');

/**
 * Form mở lúc danh sách đang tải lại, rồi bản mới về: nội dung trùng bản đã nạp thì chỉ nhận concurrencyStamp mới,
 * khác thì nạp lại toàn bộ form. Không bao giờ ghép stamp mới với nội dung cũ: làm vậy là vô hiệu guard concurrency_conflict.
 *
 * Nội dung nghiệp vụ của tài khoản trùng nhau (bỏ qua stamp, trạng thái, lần đăng nhập).
 */
export function sameUserContent(a: UserContent, b: UserContent): boolean {
  return (
    a.fullName === b.fullName &&
    (a.department?.code ?? null) === (b.department?.code ?? null) &&
    (a.position?.code ?? null) === (b.position?.code ?? null) &&
    sortedKey(a.roles.map(r => r.id)) === sortedKey(b.roles.map(r => r.id))
  );
}

/** Nội dung nghiệp vụ của vai trò trùng nhau. Mô tả null và rỗng coi như nhau. */
export function sameRoleContent(a: RoleContent, b: RoleContent): boolean {
  return a.name === b.name && (a.description ?? '') === (b.description ?? '') && sortedKey(a.permissions) === sortedKey(b.permissions);
}


/** Dự phòng khi 409 temporary_password không kèm title. */
export const TEMP_PASSWORD_FALLBACK =
  'Không cấp được quyền quản trị: mật khẩu tài khoản do người không giữ vai trò hệ thống cấp. Quản trị hệ thống cần đặt lại mật khẩu tài khoản đó trước.';

/**
 * 409 temporary_password (contract mục 6): hiện title của server, vì title nói rõ số tài khoản và việc cần làm.
 * Không phải xung đột phiên bản: form giữ nguyên dữ liệu đang nhập, không tải lại.
 */
export function temporaryPasswordMessage(title: string | null): string {
  return title?.trim() || TEMP_PASSWORD_FALLBACK;
}

// ----- Phòng ban, chức vụ (contract v1.16 mục 18.3, 18.4) -----

/** Mục ngừng dùng: `active === false`. Thiếu trường (API cũ) coi như đang dùng. */
export function isActive(item: Pick<Department, 'active'>): boolean {
  return item.active !== false;
}

/**
 * Lựa chọn cho ô Phòng ban / Chức vụ của form tài khoản: mục đang dùng, cộng mục hiện tại của tài khoản dù đã ngừng
 * (sửa tài khoản được giữ nguyên, contract 18.3). Giữ thứ tự server trả.
 */
export function assignableOptions<T extends Pick<Department, 'code' | 'active'>>(items: readonly T[], currentCode: string | null): T[] {
  return items.filter(i => isActive(i) || i.code === currentCode);
}

export interface UserFilter {
  /** Chuỗi tìm đã bỏ dấu (fold). */
  query: string;
  /** Mã phòng; rỗng = mọi phòng. */
  department: string;
  /** Mã chức vụ; rỗng = mọi chức vụ. */
  position: string;
}

/** Lọc danh sách tài khoản theo chuỗi tìm, phòng, chức vụ (khớp đúng mã, như query của GET users ở 18.4). */
export function matchUser(u: Pick<UserSummary, 'department' | 'position'>, haystack: string, f: UserFilter): boolean {
  if (f.query && !haystack.includes(f.query)) return false;
  if (f.department && u.department?.code !== f.department) return false;
  if (f.position && u.position?.code !== f.position) return false;
  return true;
}

// ----- Nhóm (contract v1.16 mục 18.5) -----

/**
 * Thêm quyền `admin:*` vào vai trò đang gắn với nhóm: server trả 409 `role_in_group`. Chỉ tính quyền thêm mới:
 * vai trò đã có sẵn quyền đó (dữ liệu cũ) thì lưu vẫn qua.
 */
export function roleInGroupBlocked(saved: Pick<Role, 'permissions' | 'groupCount'> | null, next: ReadonlySet<string>): boolean {
  if (!saved || !saved.groupCount) return false;
  const before = new Set(saved.permissions);
  return [...next].some(c => c.startsWith('admin:') && !before.has(c));
}

/** Tên nhóm trùng (contract 18.5): không phân biệt hoa thường, CÓ phân biệt dấu ("Ca đêm" khác "Cà đêm"). */
export function sameGroupName(a: string, b: string): boolean {
  return a.trim().toLocaleLowerCase('vi') === b.trim().toLocaleLowerCase('vi');
}

type GroupContent = Pick<Group, 'name' | 'description' | 'roles' | 'members'>;

/** Nội dung nghiệp vụ của nhóm trùng nhau (bỏ qua stamp, thứ tự). */
export function sameGroupContent(a: GroupContent, b: GroupContent): boolean {
  return (
    a.name === b.name &&
    (a.description ?? '') === (b.description ?? '') &&
    sortedKey(a.roles.map(r => r.id)) === sortedKey(b.roles.map(r => r.id)) &&
    sortedKey(a.members.map(m => m.id)) === sortedKey(b.members.map(m => m.id))
  );
}
