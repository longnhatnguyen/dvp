// Luật thuần của trang quản trị (contract mục 6), tách khỏi component để có spec chạy bằng esbuild + node:test.
// Chỉ import kiểu và hàm thuần, không import Angular.
import { Role, UserSummary, hasAdminPerm } from './admin.models';
import { RoleLike, permissionsOf } from './visibility';

type UserContent = Pick<UserSummary, 'fullName' | 'department' | 'roles'>;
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
