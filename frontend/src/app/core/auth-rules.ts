// Luật thuần về đăng nhập và phân quyền phía FE (contract v1.1 mục 1, 4, 5, 10).
// Không phụ thuộc Angular để chạy spec bằng node:test.
import type { TabId } from './models';
import { FAVORITE_TABS, TABS } from './tabs';

/** `me.admin` (contract mục 5; v1.16 thêm settings, org, groups). */
export type AdminArea = 'users' | 'groups' | 'roles' | 'org' | 'audit' | 'settings';
export type WorkforceScope = 'all' | 'own' | null;

export interface Department {
  code: string;
  name: string;
}

/** MeDto, contract mục 5. */
export interface Me {
  userName: string;
  fullName: string;
  department: Department | null;
  roles: string[];
  mustChangePassword: boolean;
  tabs: TabId[];
  workforceScope: WorkforceScope;
  admin: AdminArea[];
  /** Contract v1.4 mục 5 (v1.9: = có `data.sync`). Giữ tới v2.0; FE đọc `permissions` trước. */
  canSyncData?: boolean;
  /** Contract v1.9: mọi mã quyền hiệu lực, theo thứ tự danh mục. Thiếu (API cũ) thì dùng các trường cũ. */
  permissions?: string[];
  /** Contract v1.9 mục 4.2: module có ít nhất 1 màn xem được, thứ tự container, roro, finance, hr. Dựng menu từ đây. */
  modules?: ModuleCode[];
  /** Contract v1.16 mục 18.4. Thiếu (API cũ) coi như null. */
  position?: { code: string; name: string } | null;
  /** Contract v1.16 mục 18.5: tên các nhóm người này thuộc. */
  groups?: string[];
}

/** v1.19 thêm `opc`, `opr` (Điều hành Container, Điều hành Ô tô); v1.20 thêm `gate` (Quản lý vào ra). */
export type ModuleCode = 'container' | 'roro' | 'opc' | 'opr' | 'gate' | 'finance' | 'hr';

/** Quyền đồng bộ TOS và sửa kỳ ghi nhận: `data.sync` trong `permissions` (v1.9); API cũ thì theo `canSyncData`. */
export function canSync(me: Me | null): boolean {
  if (!me) return false;
  return me.permissions ? me.permissions.includes('data.sync') : !!me.canSyncData;
}

/** Kế hoạch và định mức nhập tay: `data.targets` (contract v1.19 mục 20.5). API cũ chưa có `permissions`: không. */
export function canEditTargets(me: Me | null): boolean {
  return !!me?.permissions?.includes('data.targets');
}

/** Có một mã quyền cụ thể (vd `opc.now_vessels.export`). API cũ chưa có `permissions`: không. */
export function hasPermission(me: Me | null, code: string): boolean {
  return !!me?.permissions?.includes(code);
}

export const LOGIN_PATH = '/dang-nhap';
export const CHANGE_PASSWORD_PATH = '/doi-mat-khau';
export const FORBIDDEN_PATH = '/khong-co-quyen';
/** Màn báo cáo yêu thích (contract v1.15 mục 10, 17.3). */
export const FAVORITES_PATH = '/yeu-thich';

export type AdminPageKey = 'users' | 'groups' | 'roles' | 'org' | 'login-history' | 'audit' | 'settings';

export interface AdminPage {
  /** Khoá riêng của trang (hai trang có thể chung một quyền: Lịch sử đăng nhập và Nhật ký cùng cần `audit`). */
  key: AdminPageKey;
  area: AdminArea;
  path: string;
  /** Tên quyền ở contract mục 4. */
  label: string;
  navLabel: string;
}

/**
 * Thứ tự này cũng là thứ tự chọn trang đầu khi tài khoản không có màn số liệu (contract v1.16 mục 18.6):
 * tài khoản, nhóm, vai trò, phòng ban và chức vụ, lịch sử đăng nhập, nhật ký, cài đặt; đồng bộ đứng sau (SYNC_PAGES).
 */
export const ADMIN_PAGES: readonly AdminPage[] = [
  { key: 'users', area: 'users', path: 'quan-tri/tai-khoan', label: 'Quản lý tài khoản', navLabel: 'Tài khoản' },
  { key: 'groups', area: 'groups', path: 'quan-tri/nhom', label: 'Nhóm người dùng', navLabel: 'Nhóm' },
  { key: 'roles', area: 'roles', path: 'quan-tri/vai-tro', label: 'Quản lý vai trò', navLabel: 'Vai trò' },
  { key: 'org', area: 'org', path: 'quan-tri/to-chuc', label: 'Phòng ban và chức vụ', navLabel: 'Phòng ban, chức vụ' },
  { key: 'login-history', area: 'audit', path: 'quan-tri/lich-su-dang-nhap', label: 'Lịch sử đăng nhập', navLabel: 'Lịch sử đăng nhập' },
  { key: 'audit', area: 'audit', path: 'quan-tri/nhat-ky', label: 'Xem nhật ký', navLabel: 'Nhật ký' },
  { key: 'settings', area: 'settings', path: 'quan-tri/cai-dat', label: 'Cài đặt bảo mật', navLabel: 'Cài đặt' },
];

/**
 * Đường dẫn và quyền của một trang quản trị: nguồn duy nhất cho route (`adminRoute` ở auth-guards), menu, trang đầu
 * và trang "không có quyền". Route không tự viết chuỗi đường dẫn hay quyền.
 */
export function adminPageOf(key: AdminPageKey): AdminPage {
  return ADMIN_PAGES.find(p => p.key === key)!;
}

export interface SyncPage {
  path: string;
  label: string;
  navLabel: string;
}

/** Trang cần quyền `data.sync` (contract v1.9 mục 12), nằm trong khu quản trị, sau các trang quản trị. */
export const SYNC_PAGES: readonly SyncPage[] = [
  { path: 'quan-tri/dong-bo', label: 'Đồng bộ dữ liệu', navLabel: 'Đồng bộ' },
  { path: 'quan-tri/ky-ghi-nhan', label: 'Kỳ ghi nhận chuyến tàu', navLabel: 'Kỳ ghi nhận' },
];

/** Màn "Kế hoạch và định mức" (contract v1.19 mục 20.5): trong nhóm Dữ liệu, sau "Đồng bộ". */
export const TARGETS_PAGE: SyncPage = { path: 'quan-tri/ke-hoach', label: 'Kế hoạch và định mức', navLabel: 'Kế hoạch, định mức' };

/** Phần đường dẫn, bỏ query và fragment. */
export function pathOf(url: string): string {
  return url.split(/[?#]/, 1)[0] || '/';
}

/** Màn số liệu theo thứ tự `me.tabs`, chỉ giữ tab FE biết. */
export function visibleTabs(me: Me | null): TabId[] {
  return (me?.tabs ?? []).filter(id => TABS.some(t => t.id === id));
}

export function visibleAdminPages(me: Me | null): AdminPage[] {
  return ADMIN_PAGES.filter(p => me?.admin.includes(p.area));
}

export function visibleSyncPages(me: Me | null): readonly SyncPage[] {
  return canSync(me) ? SYNC_PAGES : [];
}

/**
 * Trang đầu, contract mục 10: tab đầu tiên trong `me.tabs`, nếu không có thì trang quản trị đầu tiên được phép,
 * nếu cũng không có thì `/khong-co-quyen`. Chưa đăng nhập thì về trang đăng nhập.
 */
export function homePath(me: Me | null): string {
  if (!me) return LOGIN_PATH;
  const tab = visibleTabs(me)[0];
  if (tab) return '/' + TABS.find(t => t.id === tab)!.path;
  const admin = visibleAdminPages(me)[0] ?? visibleSyncPages(me)[0] ?? (canEditTargets(me) ? TARGETS_PAGE : undefined);
  return admin ? '/' + admin.path : FORBIDDEN_PATH;
}

export type Requirement =
  | { kind: 'tab'; tab: TabId }
  | { kind: 'admin'; area: AdminArea; label: string }
  | { kind: 'sync'; label: string }
  /** Kế hoạch và định mức (v1.19): cần `data.targets`. */
  | { kind: 'targets'; label: string }
  /** Màn Yêu thích (v1.15): cần ít nhất 1 tab số liệu. */
  | { kind: 'favorites' };

/** Quyền cần có để mở một đường dẫn trong khung; null nếu đường dẫn không đòi quyền riêng. */
export function requirementOf(url: string): Requirement | null {
  const path = pathOf(url).replace(/^\/+|\/+$/g, '');
  const tab = TABS.find(t => t.path === path);
  if (tab) return { kind: 'tab', tab: tab.id };
  if ('/' + path === FAVORITES_PATH) return { kind: 'favorites' };
  const admin = ADMIN_PAGES.find(p => p.path === path);
  if (admin) return { kind: 'admin', area: admin.area, label: admin.label };
  const sync = SYNC_PAGES.find(p => p.path === path);
  if (sync) return { kind: 'sync', label: sync.label };
  return path === TARGETS_PAGE.path ? { kind: 'targets', label: TARGETS_PAGE.label } : null;
}

export function requirementLabel(req: Requirement | null): string | null {
  if (!req) return null;
  if (req.kind === 'tab') return TABS.find(t => t.id === req.tab)?.label ?? null;
  if (req.kind === 'sync' || req.kind === 'targets') return req.label;
  if (req.kind === 'favorites') return 'Yêu thích';
  return req.label;
}

export function canOpen(me: Me | null, url: string): boolean {
  if (!me) return false;
  const req = requirementOf(url);
  if (!req) return true;
  if (req.kind === 'sync') return canSync(me);
  if (req.kind === 'targets') return canEditTargets(me);
  if (req.kind === 'favorites') return me.tabs.some(t => FAVORITE_TABS.includes(t));
  return req.kind === 'tab' ? me.tabs.includes(req.tab) : me.admin.includes(req.area);
}

export interface NavEntry {
  label: string;
  path: string;
}

/** Mọi màn tài khoản được mở, theo thứ tự trên thanh điều hướng: màn số liệu trước, trang quản trị sau. */
export function openableScreens(me: Me | null): NavEntry[] {
  return [
    ...visibleTabs(me).map(id => {
      const t = TABS.find(x => x.id === id)!;
      return { label: t.label, path: '/' + t.path };
    }),
    ...visibleAdminPages(me).map(p => ({ label: p.label, path: '/' + p.path })),
    ...visibleSyncPages(me).map(p => ({ label: p.label, path: '/' + p.path })),
    ...(canEditTargets(me) ? [{ label: TARGETS_PAGE.label, path: '/' + TARGETS_PAGE.path }] : []),
  ];
}

const URL_BASE = 'http://dvp.invalid';

/**
 * `returnUrl` hợp lệ khi bắt đầu bằng `/`, không bắt đầu bằng `//` hay `/\` và không trỏ về trang đăng nhập
 * (contract mục 10). Kiểm cả trên chuỗi thô lẫn SAU khi chuẩn hoá (`/.//a.com` chuẩn hoá thành `//a.com`),
 * rồi chỉ nhận đường dẫn của một màn đã biết. Trả về đường dẫn đã chuẩn hoá, hoặc null.
 */
export function safeReturnUrl(raw: unknown): string | null {
  if (typeof raw !== 'string' || !raw.startsWith('/') || raw.startsWith('//') || raw.startsWith('/\\')) return null;
  // Trình duyệt bỏ tab, xuống dòng và coi "\" như "/" khi phân tích URL: "/\t/a.com" thành "//a.com".
  if (/[\u0000-\u001f\u007f\\]/.test(raw)) return null;
  let url: URL;
  try {
    url = new URL(raw, URL_BASE);
  } catch {
    return null;
  }
  const path = url.pathname;
  if (url.origin !== URL_BASE || path.startsWith('//') || path.startsWith('/\\') || !isKnownPath(path)) return null;
  return path + url.search + url.hash;
}

/** Màn có trong app (trừ trang đăng nhập): trang đầu, 5 màn số liệu, Yêu thích, trang quản trị và đồng bộ, đổi mật khẩu. */
function isKnownPath(path: string): boolean {
  return path === '/' || path === CHANGE_PASSWORD_PATH || requirementOf(path) !== null;
}

/** Contract mục 1: "Thử lại sau N phút" (làm tròn lên), dưới 1 phút ghi theo giây. Thiếu số thì không ghi gì. */
export function retryAfterText(seconds: number | null | undefined): string | null {
  if (typeof seconds !== 'number' || !Number.isFinite(seconds) || seconds <= 0) return null;
  const s = Math.ceil(seconds);
  return s < 60 ? `Thử lại sau ${s} giây.` : `Thử lại sau ${Math.ceil(s / 60)} phút.`;
}

/** ProblemDetails đã đọc từ lỗi HTTP (contract mục 1). */
export interface Problem {
  /** 0 khi không tới được máy chủ. */
  status: number;
  code: string | null;
  title: string | null;
  errors: Record<string, string[]>;
  retryAfterSeconds: number | null;
}

interface HttpLikeError {
  status?: unknown;
  error?: unknown;
  headers?: { get(name: string): string | null };
}

/** Đọc ProblemDetails từ một HttpErrorResponse (hoặc vật có cùng hình dạng). Không ném lỗi với đầu vào lạ. */
export function toProblem(err: unknown): Problem {
  const e = (err && typeof err === 'object' ? err : {}) as HttpLikeError;
  const status = typeof e.status === 'number' ? e.status : 0;
  const body = e.error && typeof e.error === 'object' ? (e.error as Record<string, unknown>) : {};
  const text = (v: unknown) => (typeof v === 'string' && v.trim() ? v.trim() : null);

  const errors: Record<string, string[]> = {};
  const raw = body['errors'];
  if (raw && typeof raw === 'object') {
    for (const [key, value] of Object.entries(raw as Record<string, unknown>)) {
      const list = (Array.isArray(value) ? value : [value]).filter((x): x is string => typeof x === 'string' && !!x.trim());
      if (list.length) errors[key.charAt(0).toLowerCase() + key.slice(1)] = list;
    }
  }

  let retry = typeof body['retryAfterSeconds'] === 'number' ? (body['retryAfterSeconds'] as number) : null;
  if (retry == null) {
    const header = Number(e.headers?.get?.('Retry-After') ?? NaN);
    if (Number.isFinite(header) && header > 0) retry = header;
  }

  return { status, code: text(body['code']), title: text(body['title']), errors, retryAfterSeconds: retry };
}

/**
 * Nhóm lỗi theo cách xử lý trên giao diện:
 * - `unauthenticated` (401), `must_change` và `forbidden` (403): interceptor lo điều hướng; màn phải xoá số cũ, không có nút thử lại;
 * - `client` (4xx khác): thử lại cũng vậy, không nói chuyện kết nối;
 * - `unavailable` (mất mạng, 408, 429, 5xx): được thử lại.
 */
export type ErrorKind = 'unauthenticated' | 'must_change' | 'forbidden' | 'client' | 'unavailable';

export function errorKind(p: Problem): ErrorKind {
  if (p.status === 401) return 'unauthenticated';
  if (p.status === 403) return p.code === 'must_change_password' ? 'must_change' : 'forbidden';
  if (p.status >= 400 && p.status < 500 && p.status !== 408 && p.status !== 429) return 'client';
  return 'unavailable';
}

export interface Message {
  title: string;
  hint: string | null;
}

/** Thông báo cho mọi mã lỗi của `POST /api/auth/login` (contract mục 1, 5). Không nói rõ ô nào sai. */
export function loginError(p: Problem): Message {
  switch (p.code) {
    case 'invalid_credentials':
      return { title: p.title ?? 'Tên đăng nhập hoặc mật khẩu không đúng.', hint: null };
    case 'locked_out':
      return {
        title: p.title ?? 'Tài khoản đang bị tạm khoá vì nhập sai mật khẩu nhiều lần.',
        hint: retryAfterText(p.retryAfterSeconds),
      };
    case 'rate_limited':
      return { title: p.title ?? 'Máy này đã thử đăng nhập quá nhiều lần.', hint: retryAfterText(p.retryAfterSeconds) };
    case 'disabled':
      return { title: p.title ?? 'Tài khoản đã bị khoá.', hint: 'Liên hệ quản trị hệ thống để được mở khoá.' };
    case 'validation':
      return { title: p.title ?? 'Thông tin đăng nhập chưa hợp lệ.', hint: null };
  }
  if (p.status === 429) return { title: p.title ?? 'Máy này đã thử đăng nhập quá nhiều lần.', hint: retryAfterText(p.retryAfterSeconds) };
  return requestError(p, 'Không đăng nhập được.');
}

/** Lỗi chung của một yêu cầu gửi đi, khi không gắn được vào ô nào. */
export function requestError(p: Problem, fallback = 'Không thực hiện được yêu cầu.'): Message {
  if (p.status === 0) return { title: 'Không kết nối được máy chủ.', hint: 'Kiểm tra mạng rồi thử lại.' };
  if (p.status >= 500) return { title: 'Máy chủ đang gặp sự cố.', hint: 'Thử lại sau ít phút.' };
  switch (p.code) {
    case 'xsrf_invalid':
      return { title: 'Phiên làm việc vừa thay đổi, có thể do đăng nhập ở thẻ khác.', hint: 'Tải lại trang rồi làm lại.' };
    case 'unsupported_media_type':
      return { title: 'Yêu cầu gửi lên không đúng định dạng.', hint: 'Tải lại trang rồi thử lại.' };
  }
  return { title: p.title ?? fallback, hint: null };
}

export const PASSWORD_MIN_LENGTH = 6;

export interface PasswordCheck {
  id: 'length' | 'upper' | 'special' | 'different';
  label: string;
  ok: boolean;
}

/**
 * Quy tắc mật khẩu của contract mục 5 (v1.15), hiện sẵn và cập nhật khi gõ (báo cáo UX mục 3.4).
 * Khớp backend `PasswordPolicyValidator`: chữ hoa kể cả có dấu (Đ); ký tự đặc biệt = không phải chữ, số, khoảng trắng,
 * dấu tổ hợp, ký tự vô hình (U+0085 là khoảng trắng ở .NET nên cũng loại).
 * Độ dài đếm theo đơn vị UTF-16 như .NET `string.Length`.
 */
export function passwordChecks(current: string, next: string): PasswordCheck[] {
  return [
    { id: 'length', label: `Ít nhất ${PASSWORD_MIN_LENGTH} ký tự`, ok: next.length >= PASSWORD_MIN_LENGTH },
    { id: 'upper', label: 'Có chữ viết hoa', ok: /\p{Lu}/u.test(next) },
    { id: 'special', label: 'Có ký tự đặc biệt (vd @ # ! .)', ok: /[^\p{L}\p{Nd}\p{M}\p{Cf}\s\u0085]/u.test(next) },
    { id: 'different', label: 'Khác mật khẩu hiện tại', ok: next.length > 0 && next !== current },
  ];
}
