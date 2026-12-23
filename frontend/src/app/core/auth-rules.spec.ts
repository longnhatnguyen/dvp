import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import {
  ADMIN_PAGES,
  AdminPageKey,
  Me,
  adminPageOf,
  canOpen,
  canSync,
  errorKind,
  homePath,
  loginError,
  openableScreens,
  passwordChecks,
  requestError,
  requirementOf,
  retryAfterText,
  requirementLabel,
  safeReturnUrl,
  toProblem,
  visibleSyncPages,
} from './auth-rules';
import { visibleModules } from './tabs';

const base: Omit<Me, 'userName' | 'department' | 'roles' | 'tabs' | 'workforceScope' | 'admin'> = {
  fullName: 'Người dùng',
  mustChangePassword: false,
};

/** 6 tài khoản demo, contract mục 9. */
const ACCOUNTS: Record<string, Me> = {
  admin: { ...base, userName: 'admin', department: null, roles: ['Quản trị hệ thống'], tabs: [], workforceScope: null, admin: ['users', 'roles', 'audit'] },
  bgd: {
    ...base, userName: 'bgd', department: null, roles: ['Ban Giám đốc'],
    tabs: ['overview', 'throughput', 'operations', 'workforce', 'finance'], workforceScope: 'all', admin: [],
  },
  'tp.khaithac': {
    ...base, userName: 'tp.khaithac', department: { code: 'KTCT', name: 'Khai thác cầu tàu' }, roles: ['Khai thác', 'Trưởng đơn vị'],
    tabs: ['overview', 'throughput', 'operations', 'workforce'], workforceScope: 'own', admin: [],
  },
  'tp.kythuat': {
    ...base, userName: 'tp.kythuat', department: { code: 'KTVT', name: 'Kỹ thuật – Vật tư' }, roles: ['Kỹ thuật – Cơ giới', 'Trưởng đơn vị'],
    tabs: ['overview', 'operations', 'workforce'], workforceScope: 'own', admin: [],
  },
  'tp.taichinh': {
    ...base, userName: 'tp.taichinh', department: { code: 'TCKT', name: 'Tài chính – Kế toán' }, roles: ['Tài chính – Kế toán', 'Trưởng đơn vị'],
    tabs: ['overview', 'workforce', 'finance'], workforceScope: 'own', admin: [],
  },
  nhansu: {
    ...base, userName: 'nhansu', department: { code: 'HCNS', name: 'Hành chính – Nhân sự' }, roles: ['Nhân sự'],
    tabs: ['overview', 'workforce'], workforceScope: 'all', admin: [],
  },
};

describe('homePath (contract mục 10)', () => {
  test('tab đầu tiên, rồi trang quản trị đầu tiên, rồi /khong-co-quyen', () => {
    assert.equal(homePath(ACCOUNTS['admin']), '/quan-tri/tai-khoan');
    assert.equal(homePath(ACCOUNTS['bgd']), '/tong-quan');
    assert.equal(homePath(ACCOUNTS['nhansu']), '/tong-quan');
    // v1.16 mục 18.6: quyền audit mở cả Lịch sử đăng nhập lẫn Nhật ký; Lịch sử đăng nhập đứng trước.
    assert.equal(homePath({ ...ACCOUNTS['admin'], admin: ['audit'] }), '/quan-tri/lich-su-dang-nhap');
    assert.equal(homePath({ ...ACCOUNTS['admin'], admin: [] }), '/khong-co-quyen');
    assert.equal(homePath(null), '/dang-nhap');
  });
});

describe('openableScreens khớp cột "Thấy" ở contract mục 9', () => {
  const expected: Record<string, string[]> = {
    admin: ['Quản lý tài khoản', 'Quản lý vai trò', 'Lịch sử đăng nhập', 'Xem nhật ký'],
    bgd: ['Tổng quan', 'Sản lượng', 'Hiệu suất khai thác', 'Nhân sự & Lương', 'Tài chính'],
    'tp.khaithac': ['Tổng quan', 'Sản lượng', 'Hiệu suất khai thác', 'Nhân sự & Lương'],
    'tp.kythuat': ['Tổng quan', 'Hiệu suất khai thác', 'Nhân sự & Lương'],
    'tp.taichinh': ['Tổng quan', 'Nhân sự & Lương', 'Tài chính'],
    nhansu: ['Tổng quan', 'Nhân sự & Lương'],
  };
  for (const [name, labels] of Object.entries(expected)) {
    test(name, () => assert.deepEqual(openableScreens(ACCOUNTS[name]).map(s => s.label), labels));
  }
});

describe('canOpen / requirementOf', () => {
  test('theo tab và khu quản trị, bỏ qua query', () => {
    const kt = ACCOUNTS['tp.kythuat'];
    assert.equal(canOpen(kt, '/nhan-su?period=year'), true);
    assert.equal(canOpen(kt, '/tai-chinh'), false);
    assert.equal(canOpen(kt, '/quan-tri/vai-tro'), false);
    assert.equal(canOpen(kt, '/khong-co-quyen'), true);
    assert.equal(canOpen(ACCOUNTS['admin'], '/quan-tri/nhat-ky'), true);
    assert.equal(canOpen(null, '/tong-quan'), false);
    assert.deepEqual(requirementOf('/quan-tri/tai-khoan/'), { kind: 'admin', area: 'users', label: 'Quản lý tài khoản' });
    assert.equal(requirementOf('/doi-mat-khau'), null);
  });
  test('v1.15 /yeu-thich: cần ít nhất 1 tab số liệu (contract mục 10)', () => {
    assert.deepEqual(requirementOf('/yeu-thich?period=week'), { kind: 'favorites' });
    assert.equal(requirementLabel(requirementOf('/yeu-thich')), 'Yêu thích');
    assert.equal(canOpen(ACCOUNTS['bgd'], '/yeu-thich'), true);
    // Chỉ quản trị: không có tab nào.
    assert.equal(canOpen(ACCOUNTS['admin'], '/yeu-thich'), false);
    // Chỉ có tab chưa có số (Tài chính, Nhân sự): không phải tab số liệu.
    assert.equal(canOpen({ ...ACCOUNTS['nhansu'], tabs: ['workforce', 'finance'] }, '/yeu-thich'), false);
  });
});

describe('safeReturnUrl (contract mục 10)', () => {
  test('giữ đường dẫn nội bộ', () => {
    assert.equal(safeReturnUrl('/nhan-su?period=year&index=1'), '/nhan-su?period=year&index=1');
    assert.equal(safeReturnUrl('/'), '/');
    assert.equal(safeReturnUrl('/tong-quan#x'), '/tong-quan#x');
    assert.equal(safeReturnUrl('/quan-tri/nhat-ky?page=2'), '/quan-tri/nhat-ky?page=2');
    assert.equal(safeReturnUrl('/doi-mat-khau'), '/doi-mat-khau');
    assert.equal(safeReturnUrl('/./tai-chinh'), '/tai-chinh');
    // v1.15: hết phiên ở màn Yêu thích thì đăng nhập lại về đúng màn đó.
    assert.equal(safeReturnUrl('/yeu-thich?period=week'), '/yeu-thich?period=week');
  });
  test('chặn chuyển ra ngoài và trang đăng nhập', () => {
    for (const bad of ['//evil.com', '/\\evil.com', '/\t/evil.com', '/\n/evil.com', 'https://evil.com', 'evil.com', '', '/dang-nhap',
      '/dang-nhap?returnUrl=/x', '/a/../dang-nhap', '/x\\y',
      // Dot-segment: chuẩn hoá xong mới thành "//evil.test" (review CR7, Critical 1).
      '/.//evil.test/dang-nhap', '/%2e//evil.test/', '/%2E//evil.test/', '/tong-quan/..//evil.test/x?a=1', '/./%2F/evil.test',
      '/%2e%2e//evil.test', '/a/b/../..//evil.test', '/%5Cevil.test', '/%5C%5Cevil.test', '/%2F%2Fevil.test',
      // Đường dẫn lạ hoặc không phải màn đã biết.
      '/khong-ton-tai', '/khong-co-quyen?trang=x', '/dang-nhap/x']) {
      assert.equal(safeReturnUrl(bad), null, JSON.stringify(bad));
    }
    assert.equal(safeReturnUrl(null), null);
    assert.equal(safeReturnUrl(42), null);
  });
});

describe('retryAfterText (contract mục 1)', () => {
  test('dưới 1 phút ghi giây, từ 1 phút làm tròn lên theo phút', () => {
    assert.equal(retryAfterText(1), 'Thử lại sau 1 giây.');
    assert.equal(retryAfterText(42.2), 'Thử lại sau 43 giây.');
    assert.equal(retryAfterText(59), 'Thử lại sau 59 giây.');
    assert.equal(retryAfterText(60), 'Thử lại sau 1 phút.');
    assert.equal(retryAfterText(61), 'Thử lại sau 2 phút.');
    assert.equal(retryAfterText(900), 'Thử lại sau 15 phút.');
  });
  test('thiếu số thì không ghi', () => {
    assert.equal(retryAfterText(null), null);
    assert.equal(retryAfterText(undefined), null);
    assert.equal(retryAfterText(0), null);
    assert.equal(retryAfterText(Number.NaN), null);
  });
});

describe('toProblem', () => {
  test('đọc ProblemDetails', () => {
    const p = toProblem({ status: 401, error: { status: 401, code: 'locked_out', title: 'Tạm khoá', retryAfterSeconds: 120 } });
    assert.deepEqual(p, { status: 401, code: 'locked_out', title: 'Tạm khoá', errors: {}, retryAfterSeconds: 120 });
  });
  test('errors về camelCase, header Retry-After làm dự phòng', () => {
    const p = toProblem({
      status: 429,
      error: { code: 'rate_limited', errors: { NewPassword: ['Quá ngắn'], x: 'một chuỗi' } },
      headers: { get: (n: string) => (n === 'Retry-After' ? '30' : null) },
    });
    assert.deepEqual(p.errors, { newPassword: ['Quá ngắn'], x: ['một chuỗi'] });
    assert.equal(p.retryAfterSeconds, 30);
  });
  test('lỗi mạng hoặc thân không phải JSON', () => {
    assert.deepEqual(toProblem({ status: 0, error: new Error('x') }).status, 0);
    assert.equal(toProblem({ status: 502, error: 'Bad Gateway' }).title, null);
    assert.equal(toProblem(undefined).status, 0);
  });
});

describe('errorKind', () => {
  const kind = (status: number, code?: string) => errorKind(toProblem({ status, error: { code } }));
  test('theo status', () => {
    assert.equal(kind(0), 'unavailable');
    assert.equal(kind(401, 'unauthenticated'), 'unauthenticated');
    assert.equal(kind(403, 'must_change_password'), 'must_change');
    assert.equal(kind(403, 'forbidden_tab'), 'forbidden');
    assert.equal(kind(403, 'forbidden'), 'forbidden');
    assert.equal(kind(400, 'validation'), 'client');
    assert.equal(kind(404), 'client');
    assert.equal(kind(429), 'unavailable');
    assert.equal(kind(500), 'unavailable');
    assert.equal(kind(504), 'unavailable');
  });
});

describe('loginError: mỗi mã có thông báo tiếng Việt', () => {
  const err = (status: number, body: object) => loginError(toProblem({ status, error: body }));
  test('dùng title của server, thêm gợi ý khi cần', () => {
    assert.deepEqual(err(401, { code: 'invalid_credentials', title: 'Sai tên đăng nhập hoặc mật khẩu.' }), {
      title: 'Sai tên đăng nhập hoặc mật khẩu.', hint: null,
    });
    assert.equal(err(401, { code: 'locked_out', title: 'Tạm khoá.', retryAfterSeconds: 840 }).hint, 'Thử lại sau 14 phút.');
    assert.equal(err(429, { code: 'rate_limited', title: 'Quá nhiều lần.', retryAfterSeconds: 42 }).hint, 'Thử lại sau 42 giây.');
    assert.equal(err(401, { code: 'disabled', title: 'Bị khoá.' }).hint, 'Liên hệ quản trị hệ thống để được mở khoá.');
  });
  test('thiếu retryAfterSeconds thì chỉ hiện title; thiếu title thì có câu dự phòng', () => {
    assert.deepEqual(err(401, { code: 'locked_out', title: 'Tạm khoá.' }), { title: 'Tạm khoá.', hint: null });
    for (const code of ['invalid_credentials', 'locked_out', 'disabled', 'validation', 'rate_limited']) {
      assert.ok(err(code === 'rate_limited' ? 429 : 401, { code }).title.length > 5, code);
    }
  });
  test('mất mạng, 5xx, 415', () => {
    assert.equal(loginError(toProblem({ status: 0 })).title, 'Không kết nối được máy chủ.');
    assert.equal(loginError(toProblem({ status: 500, error: 'x' })).title, 'Máy chủ đang gặp sự cố.');
    assert.equal(err(415, { code: 'unsupported_media_type' }).title, 'Yêu cầu gửi lên không đúng định dạng.');
    assert.equal(requestError(toProblem({ status: 400, error: { code: 'xsrf_invalid' } })).hint, 'Tải lại trang rồi làm lại.');
  });
});

describe('passwordChecks (contract mục 5)', () => {
  const ok = (cur: string, next: string) => Object.fromEntries(passwordChecks(cur, next).map(c => [c.id, c.ok]));
  test('từng quy tắc', () => {
    assert.deepEqual(ok('', ''), { length: false, upper: false, special: false, different: false });
    assert.deepEqual(ok('cu', 'Ab@'), { length: false, upper: true, special: true, different: true });
    assert.deepEqual(ok('cu', 'Đăng@1'), { length: true, upper: true, special: true, different: true });
    assert.deepEqual(ok('Abc#12', 'Abc#12'), { length: true, upper: true, special: true, different: false });
    assert.deepEqual(ok('x', 'abcdef!'), { length: true, upper: false, special: true, different: true });
    // Chữ có dấu và khoảng trắng không phải ký tự đặc biệt (khớp backend).
    assert.deepEqual(ok('x', 'ABCDEFăê'), { length: true, upper: true, special: false, different: true });
    assert.deepEqual(ok('x', 'Abc def'), { length: true, upper: true, special: false, different: true });
    // Chữ số không phải ký tự đặc biệt; dấu tổ hợp (NFD) và ký tự vô hình cũng không.
    assert.deepEqual(ok('x', 'Abcdef12'), { length: true, upper: true, special: false, different: true });
    assert.deepEqual(ok('x', 'Matkha\u0302\u0301u'), { length: true, upper: true, special: false, different: true });
    assert.deepEqual(ok('x', 'Abcdef\u200b\ufeff'), { length: true, upper: true, special: false, different: true });
  });
});

describe('quyền data.sync (contract v1.9): trang đồng bộ và kỳ ghi nhận', () => {
  const syncer: Me = { ...ACCOUNTS['admin'], canSyncData: true, permissions: ['admin:users', 'admin:roles', 'admin:audit', 'data.sync'] };
  test('chỉ mở được khi có data.sync', () => {
    assert.equal(canOpen(syncer, '/quan-tri/dong-bo'), true);
    assert.equal(canOpen(syncer, '/quan-tri/ky-ghi-nhan?thang=2026-11'), true);
    assert.equal(canOpen({ ...syncer, canSyncData: false, permissions: ['admin:users'] }, '/quan-tri/dong-bo'), false);
    assert.equal(canOpen(ACCOUNTS['bgd'], '/quan-tri/ky-ghi-nhan'), false);
  });
  test('permissions có thì đọc permissions; mã cũ data:sync không tính', () => {
    assert.equal(canSync({ ...syncer, canSyncData: true, permissions: ['data:sync'] }), false);
    assert.equal(canSync({ ...syncer, canSyncData: false, permissions: ['data.sync'] }), true);
  });
  test('API cũ chưa có permissions: theo canSyncData, thiếu thì coi là không', () => {
    assert.equal(canSync({ ...ACCOUNTS['admin'], canSyncData: true }), true);
    assert.equal(canSync(ACCOUNTS['admin']), false);
    assert.equal(canSync(null), false);
  });
  test('menu chỉ có 2 trang này khi có quyền, nằm sau trang quản trị', () => {
    assert.deepEqual(visibleSyncPages(ACCOUNTS['bgd']), []);
    assert.deepEqual(openableScreens(syncer).map(s => s.path).slice(-2), ['/quan-tri/dong-bo', '/quan-tri/ky-ghi-nhan']);
  });
  test('tài khoản chỉ có data:sync: trang đầu là Đồng bộ dữ liệu, không phải /khong-co-quyen', () => {
    assert.equal(homePath({ ...syncer, admin: [] }), '/quan-tri/dong-bo');
    assert.equal(homePath(syncer), '/quan-tri/tai-khoan');
  });
  test('returnUrl tới trang đồng bộ là hợp lệ; requirementOf mang nhãn để báo "không còn quyền xem …"', () => {
    assert.equal(safeReturnUrl('/quan-tri/ky-ghi-nhan?thang=2026-11'), '/quan-tri/ky-ghi-nhan?thang=2026-11');
    assert.deepEqual(requirementOf('/quan-tri/dong-bo'), { kind: 'sync', label: 'Đồng bộ dữ liệu' });
  });
});

describe('menu theo module (contract v1.9 mục 10)', () => {
  const keys = (tabs: Me['tabs'], modules?: string[]) => visibleModules(tabs, modules).map(m => m.key);
  test('dựng từ me.modules; Tổng quan theo tab overview; Hàng rời, Container, RoRo cũ, Quản lý vào ra, Tài chính không hiện', () => {
    assert.deepEqual(keys(['overview', 'throughput', 'roro'], ['container', 'roro']), ['overview']);
    assert.deepEqual(keys(['overview', 'roro'], ['roro']), ['overview']);
    assert.deepEqual(keys(['overview', 'gate', 'workforce', 'finance'], ['gate', 'finance', 'hr']), ['overview', 'workforce']);
  });
  test('modules khác tabs: menu đi theo modules, không theo tabs', () => {
    // tabs có throughput nhưng modules chỉ có roro: không có Container, Hàng rời; tabs không có workforce nhưng modules có hr: có Nhân sự.
    assert.deepEqual(keys(['overview', 'throughput'], ['opc', 'hr']), ['overview', 'opc', 'workforce']);
  });
  test('modules rỗng: chỉ còn Tổng quan nếu có tab overview', () => {
    assert.deepEqual(keys([], []), []);
  });
  test('API cũ chưa có modules: theo tabs như trước', () => {
    assert.deepEqual(keys(['overview', 'opc_now']), ['overview', 'opc']);
  });
});

describe('v1.16 mục 18.6: quyền quản trị mới, thứ tự trang quản trị', () => {
  const all: Me = { ...ACCOUNTS['admin'], admin: ['settings', 'audit', 'org', 'roles', 'groups', 'users'], permissions: ['data.sync'] };

  test('thứ tự menu và trang đầu: tài khoản, nhóm, vai trò, phòng ban và chức vụ, lịch sử đăng nhập, nhật ký, cài đặt, rồi đồng bộ', () => {
    assert.deepEqual(openableScreens(all).map(s => s.path), [
      '/quan-tri/tai-khoan', '/quan-tri/nhom', '/quan-tri/vai-tro', '/quan-tri/to-chuc', '/quan-tri/lich-su-dang-nhap',
      '/quan-tri/nhat-ky', '/quan-tri/cai-dat', '/quan-tri/dong-bo', '/quan-tri/ky-ghi-nhan',
    ]);
  });

  test('trang đầu là trang quản trị đầu tiên được phép, không phụ thuộc thứ tự của me.admin', () => {
    const only = (admin: Me['admin']) => homePath({ ...ACCOUNTS['admin'], admin });
    assert.equal(only(['settings', 'groups']), '/quan-tri/nhom');
    assert.equal(only(['settings', 'org']), '/quan-tri/to-chuc');
    assert.equal(only(['settings']), '/quan-tri/cai-dat');
    assert.equal(only(['audit', 'roles']), '/quan-tri/vai-tro');
    // Có màn số liệu thì vẫn về màn số liệu đầu tiên.
    assert.equal(homePath({ ...ACCOUNTS['bgd'], admin: ['groups', 'org', 'settings'] }), '/tong-quan');
    // Chỉ có data.sync sau các trang quản trị: settings đứng trước đồng bộ.
    assert.equal(homePath({ ...ACCOUNTS['admin'], admin: ['settings'], permissions: ['data.sync'] }), '/quan-tri/cai-dat');
  });

  test('route quản trị lấy đường dẫn và quyền từ ADMIN_PAGES: đúng bảng của contract (mục 10, 18.6)', () => {
    // app.routes.ts dựng route bằng adminRoute(key) = { path, adminGuard(area) } của adminPageOf(key).
    // Đổi sai quyền hay đường dẫn của một trang ở ADMIN_PAGES thì test này đỏ.
    const expected: Record<AdminPageKey, [string, string]> = {
      users: ['quan-tri/tai-khoan', 'users'],
      groups: ['quan-tri/nhom', 'groups'],
      roles: ['quan-tri/vai-tro', 'roles'],
      org: ['quan-tri/to-chuc', 'org'],
      'login-history': ['quan-tri/lich-su-dang-nhap', 'audit'],
      audit: ['quan-tri/nhat-ky', 'audit'],
      settings: ['quan-tri/cai-dat', 'settings'],
    };
    for (const [key, [path, area]] of Object.entries(expected) as [AdminPageKey, [string, string]][]) {
      const p = adminPageOf(key);
      assert.deepEqual([p.path, p.area], [path, area], key);
    }
    assert.equal(ADMIN_PAGES.length, Object.keys(expected).length);
  });

  test('guard: mỗi màn mới cần đúng quyền của nó (adminGuard dùng canOpen/requirementOf)', () => {
    const cases: [string, Me['admin'][number]][] = [
      ['/quan-tri/nhom', 'groups'],
      ['/quan-tri/to-chuc', 'org'],
      ['/quan-tri/cai-dat', 'settings'],
      ['/quan-tri/lich-su-dang-nhap', 'audit'],
    ];
    for (const [path, area] of cases) {
      assert.equal(requirementOf(path)?.kind, 'admin', path);
      assert.equal(canOpen({ ...ACCOUNTS['admin'], admin: [area] }, path), true, `${path} với ${area}`);
      const others = (['users', 'groups', 'roles', 'org', 'audit', 'settings'] as const).filter(a => a !== area);
      assert.equal(canOpen({ ...ACCOUNTS['admin'], admin: [...others] }, path), false, `${path} thiếu ${area}`);
    }
    // Quyền mới không mở trang cũ.
    assert.equal(canOpen({ ...ACCOUNTS['admin'], admin: ['groups', 'org', 'settings'] }, '/quan-tri/tai-khoan'), false);
    assert.equal(canOpen({ ...ACCOUNTS['admin'], admin: ['groups', 'org', 'settings'] }, '/quan-tri/nhat-ky'), false);
  });

  test('nhãn màn cho trang "không có quyền": hai trang chung quyền audit vẫn đúng tên', () => {
    assert.equal(requirementLabel(requirementOf('/quan-tri/lich-su-dang-nhap')), 'Lịch sử đăng nhập');
    assert.equal(requirementLabel(requirementOf('/quan-tri/nhat-ky')), 'Xem nhật ký');
    assert.equal(requirementLabel(requirementOf('/quan-tri/to-chuc')), 'Phòng ban và chức vụ');
    assert.equal(safeReturnUrl('/quan-tri/cai-dat'), '/quan-tri/cai-dat');
  });
});
