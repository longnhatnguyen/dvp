import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  AuditPage, AuditQuery, CreateUserRequest, CreateUserResponse, Department, Group, GroupRequest, LoginHistoryPage,
  LoginHistoryQuery, MeLite, OrgItem, Position, Role, RoleRequest, SecuritySettings, UpdateUserRequest, UserSummary,
} from './admin.models';
import { temporaryPasswordMessage } from './admin-rules';
import { PermissionTree } from './permission-tree';

const BASE = '/api/admin';

/**
 * Mọi lời gọi API của trang quản trị. URL tương đối để HttpClient tự gắn X-XSRF-TOKEN (contract mục 2).
 * Các hàm `…Resource()` tạo httpResource nên phải gọi trong injection context (khởi tạo field của component).
 */
@Injectable({ providedIn: 'root' })
export class AdminApi {
  private readonly http = inject(HttpClient);

  meResource() {
    return httpResource<MeLite>(() => '/api/auth/me');
  }
  usersResource() {
    return httpResource<UserSummary[]>(() => `${BASE}/users`);
  }
  rolesResource() {
    return httpResource<Role[]>(() => `${BASE}/roles`);
  }
  /** Cây quyền (contract v1.9 mục 6), cần `admin:roles`. Nguồn duy nhất của danh mục quyền trên giao diện. */
  permissionsResource() {
    return httpResource<PermissionTree>(() => `${BASE}/permissions`);
  }
  departmentsResource() {
    return httpResource<Department[]>(() => `${BASE}/departments`);
  }
  /** v1.16 mục 18.4: cần `admin:users` hoặc `admin:org`. */
  positionsResource() {
    return httpResource<Position[]>(() => `${BASE}/positions`);
  }
  /** v1.16 mục 18.5: cần `admin:groups` hoặc `admin:users`. */
  groupsResource() {
    return httpResource<Group[]>(() => `${BASE}/groups`);
  }
  settingsResource() {
    return httpResource<SecuritySettings>(() => `${BASE}/settings`);
  }
  /** v1.16 mục 18.2. `user` cũng chỉ là tìm chuỗi con như nhật ký (mục 7). */
  loginHistoryResource(query: () => LoginHistoryQuery | undefined) {
    return httpResource<LoginHistoryPage>(() => {
      const q = query();
      if (!q) return undefined;
      const params: Record<string, string | number> = { from: q.from, to: q.to, page: q.page, pageSize: q.pageSize };
      if (q.user) params['user'] = q.user;
      if (q.result) params['result'] = q.result;
      return { url: `${BASE}/login-history`, params };
    });
  }
  /** Lịch sử của chính mình (90 ngày gần nhất), mọi tài khoản đã đăng nhập. */
  myLoginHistoryResource(page: () => { page: number; pageSize: number } | undefined) {
    return httpResource<LoginHistoryPage>(() => {
      const p = page();
      return p ? { url: '/api/me/login-history', params: { page: p.page, pageSize: p.pageSize } } : undefined;
    });
  }
  auditResource(query: () => AuditQuery | undefined) {
    return httpResource<AuditPage>(() => {
      const q = query();
      if (!q) return undefined;
      const params: Record<string, string | number> = { from: q.from, to: q.to, page: q.page, pageSize: q.pageSize };
      if (q.user) params['user'] = q.user;
      if (q.action) params['action'] = q.action;
      return { url: `${BASE}/audit`, params };
    });
  }

  createUser(body: CreateUserRequest) {
    return firstValueFrom(this.http.post<CreateUserResponse>(`${BASE}/users`, body));
  }
  updateUser(id: string, body: UpdateUserRequest) {
    return firstValueFrom(this.http.put<UserSummary>(`${BASE}/users/${encodeURIComponent(id)}`, body));
  }
  resetPassword(id: string) {
    return firstValueFrom(this.http.post<{ temporaryPassword: string }>(`${BASE}/users/${encodeURIComponent(id)}/reset-password`, null));
  }
  setDisabled(id: string, disabled: boolean) {
    return firstValueFrom(this.http.post<void>(`${BASE}/users/${encodeURIComponent(id)}/${disabled ? 'disable' : 'enable'}`, null));
  }
  createRole(body: RoleRequest) {
    return firstValueFrom(this.http.post<Role>(`${BASE}/roles`, body));
  }
  updateRole(id: string, body: RoleRequest) {
    return firstValueFrom(this.http.put<Role>(`${BASE}/roles/${encodeURIComponent(id)}`, body));
  }
  deleteRole(id: string) {
    return firstValueFrom(this.http.delete<void>(`${BASE}/roles/${encodeURIComponent(id)}`));
  }
  createGroup(body: GroupRequest) {
    return firstValueFrom(this.http.post<Group>(`${BASE}/groups`, body));
  }
  updateGroup(id: string, body: GroupRequest) {
    return firstValueFrom(this.http.put<Group>(`${BASE}/groups/${encodeURIComponent(id)}`, body));
  }
  deleteGroup(id: string) {
    return firstValueFrom(this.http.delete<void>(`${BASE}/groups/${encodeURIComponent(id)}`));
  }
  /** Phòng ban (`departments`) hoặc chức vụ (`positions`): cùng luật (v1.16 mục 18.3, 18.4). */
  createOrgItem(kind: OrgKind, body: { code: string; name: string }) {
    return firstValueFrom(this.http.post<OrgItem>(`${BASE}/${kind}`, body));
  }
  updateOrgItem(kind: OrgKind, code: string, body: { name: string; active: boolean }) {
    return firstValueFrom(this.http.put<OrgItem>(`${BASE}/${kind}/${encodeURIComponent(code)}`, body));
  }
  updateSettings(body: Omit<SecuritySettings, 'updatedAt' | 'updatedBy'>) {
    return firstValueFrom(this.http.put<SecuritySettings>(`${BASE}/settings`, body));
  }
}

export type OrgKind = 'departments' | 'positions';

// ----- Lỗi (contract mục 1) -----

export interface Problem {
  status: number;
  code: string | null;
  title: string | null;
  /** Lỗi validate theo trường (camelCase). */
  errors: Record<string, string[]>;
  /** 429 rate_limited, locked_out: số giây còn phải chờ (contract mục 1). */
  retryAfterSeconds: number | null;
}

export function toProblem(err: unknown): Problem {
  if (err instanceof HttpErrorResponse) {
    const body = (typeof err.error === 'object' && err.error) || {};
    const errors = typeof body.errors === 'object' && body.errors ? (body.errors as Record<string, string[]>) : {};
    return {
      status: err.status,
      code: typeof body.code === 'string' ? body.code : null,
      title: typeof body.title === 'string' ? body.title : null,
      errors,
      retryAfterSeconds: typeof body.retryAfterSeconds === 'number' && body.retryAfterSeconds > 0 ? body.retryAfterSeconds : null,
    };
  }
  return { status: 0, code: null, title: null, errors: {}, retryAfterSeconds: null };
}

/** Mỗi mã 409 một thông điệp riêng, nói rõ việc cần làm tiếp. */
export const CONFLICT_MESSAGES: Record<string, string> = {
  username_taken: 'Tên đăng nhập này đã có người dùng. Hãy chọn tên khác.',
  role_name_taken: 'Đã có vai trò mang tên này (không phân biệt chữ hoa, chữ thường). Hãy đặt tên khác.',
  role_in_use: 'Không xoá được: vai trò vẫn đang được gán cho tài khoản hoặc nhóm. Gỡ vai trò khỏi các tài khoản, nhóm đó trước.',
  system_role: 'Vai trò hệ thống không xoá được và luôn phải giữ quyền Quản lý tài khoản, Quản lý vai trò.',
  last_admin: 'Không thực hiện được: hệ thống phải còn ít nhất một tài khoản đang hoạt động có vai trò hệ thống.',
  self_action: 'Bạn không thể tự khoá hoặc tự đặt lại mật khẩu của mình. Để đổi mật khẩu, dùng trang Đổi mật khẩu.',
  concurrency_conflict: 'Tài khoản vừa được người khác sửa. Đã tải lại thông tin mới nhất, hãy kiểm tra rồi làm lại.',
  // v1.16 mục 18
  group_admin_role: 'Nhóm không được gắn vai trò có quyền quản trị. Quyền quản trị chỉ gán thẳng cho tài khoản.',
  role_in_group: 'Vai trò đang gắn với nhóm nên không thêm được quyền quản trị. Gỡ vai trò khỏi các nhóm đó trước.',
  group_name_taken: 'Đã có nhóm mang tên này (không phân biệt chữ hoa, chữ thường). Hãy đặt tên khác.',
  department_code_taken: 'Mã phòng ban này đã có (không phân biệt chữ hoa, chữ thường). Hãy chọn mã khác.',
  position_code_taken: 'Mã chức vụ này đã có (không phân biệt chữ hoa, chữ thường). Hãy chọn mã khác.',
};

/** concurrency_conflict ở nhóm và cài đặt: cùng ý, khác đối tượng. */
export const GROUP_CONFLICT = 'Nhóm vừa được người khác sửa. Đã tải lại bản mới nhất, hãy kiểm tra rồi làm lại.';
export const SETTINGS_CONFLICT = 'Cài đặt vừa được người khác sửa. Đã tải lại bản mới nhất, hãy kiểm tra rồi làm lại.';

/** concurrency_conflict khi sửa vai trò: cùng ý, khác đối tượng. */
export const ROLE_CONFLICT = 'Vai trò vừa được người khác sửa. Đã tải lại quyền mới nhất, hãy kiểm tra rồi làm lại.';

/** 429 có thể tới từ bất kỳ API nào. Dưới 1 phút ghi theo giây, còn lại làm tròn lên theo phút (contract mục 1). */
export function rateLimitMessage(p: Problem): string {
  const s = p.retryAfterSeconds;
  if (!s) return 'Bạn thao tác quá nhanh. Đợi một lát rồi thử lại.';
  return `Bạn thao tác quá nhanh, thử lại sau ${s < 60 ? `${s} giây` : `${Math.ceil(s / 60)} phút`}.`;
}

/** 403 khi đụng tới quyền quản trị mà người thao tác không giữ vai trò hệ thống (contract mục 6). */
export const ADMIN_PERM_REASON = 'Chỉ người giữ vai trò hệ thống mới gán, gỡ hoặc sửa quyền quản trị.';

/** Câu báo lỗi chung cho một thao tác ghi. Lỗi theo trường (400 validation) do form tự gắn vào ô. */
export function problemMessage(p: Problem, notFound = 'Không tìm thấy mục này. Có thể nó vừa bị xoá.'): string {
  if (p.status === 429) return rateLimitMessage(p);
  if (p.status === 409 && p.code === 'temporary_password') return temporaryPasswordMessage(p.title);
  if (p.status === 409 && p.code && CONFLICT_MESSAGES[p.code]) return CONFLICT_MESSAGES[p.code];
  if (p.status === 404) return notFound;
  // 403 forbidden có title nói rõ lý do (vd. đích có quyền quản trị, contract mục 6): hiện đúng lý do đó.
  if (p.status === 403) return (p.code === 'forbidden' && p.title) || 'Tài khoản của bạn không còn quyền làm thao tác này. Quyền có thể vừa được thay đổi.';
  if (p.code === 'xsrf_invalid') return 'Mã bảo vệ phiên đã cũ. Tải lại trang rồi làm lại.';
  if (p.status === 400) return p.title ?? 'Dữ liệu chưa hợp lệ. Kiểm tra lại các ô được đánh dấu.';
  if (p.status === 0 || p.status >= 500) return 'Không kết nối được máy chủ. Thông tin bạn nhập vẫn còn, hãy thử lại.';
  return p.title ?? 'Có lỗi xảy ra. Hãy thử lại.';
}

/**
 * Lỗi khi tải dữ liệu của trang. `forbidden`: hiện trạng thái không có quyền, không có nút Thử lại.
 * `retry`: chỉ có với lỗi mạng, 5xx, 429; 400 là do tham số, thử lại cũng vậy.
 */
export function loadError(err: unknown): { forbidden: boolean; retry: boolean; message: string } {
  const p = toProblem(err);
  if (p.status === 403) return { forbidden: true, retry: false, message: 'Tài khoản của bạn không có quyền xem mục này. Quyền có thể vừa được thay đổi.' };
  if (p.status === 429) return { forbidden: false, retry: true, message: rateLimitMessage(p) };
  if (p.status === 0 || p.status >= 500) return { forbidden: false, retry: true, message: 'Không kết nối được máy chủ. Thử lại sau ít phút.' };
  if (p.status === 400) {
    const first = Object.values(p.errors).flat()[0];
    return { forbidden: false, retry: false, message: first ?? p.title ?? 'Bộ lọc không hợp lệ.' };
  }
  return { forbidden: false, retry: true, message: p.title ?? 'Không tải được dữ liệu.' };
}

// ----- Ngày giờ (giờ Việt Nam, contract mục 7) -----
const VN_TZ = 'Asia/Ho_Chi_Minh';
const dateTimeFmt = new Intl.DateTimeFormat('vi-VN', {
  timeZone: VN_TZ, day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', hour12: false,
});

/** "16/12/2026 20:05" theo giờ Việt Nam: ngày trước, giờ sau (vi-VN mặc định đặt giờ trước). */
export function formatVnDateTime(iso: string | null): string {
  if (!iso) return '';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  const p = Object.fromEntries(dateTimeFmt.formatToParts(d).map(x => [x.type, x.value]));
  return `${p['day']}/${p['month']}/${p['year']} ${p['hour']}:${p['minute']}`;
}

/** Bỏ dấu, chữ thường: để tìm "nguyen van a" ra "Nguyễn Văn A". */
export function fold(s: string): string {
  return s.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase().trim();
}
