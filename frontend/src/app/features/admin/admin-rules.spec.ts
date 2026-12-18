// Chạy: npx esbuild src/app/features/admin/admin-rules.spec.ts --bundle --platform=node --format=esm --outfile=<tmp>/admin-rules.mjs
//       node --test <tmp>/admin-rules.mjs
import { deepStrictEqual, strictEqual } from 'node:assert/strict';
import { describe, it } from 'node:test';
import {
  TEMP_PASSWORD_FALLBACK, adminTargetReadOnly, assignableOptions, matchUser, roleInGroupBlocked, sameGroupContent, sameGroupName, sameRoleContent,
  sameUserContent, savedUserPermissions, temporaryPasswordMessage,
} from './admin-rules';
import { SETTINGS_RANGES, parseSetting } from './settings-rules';
import { AUDIT_LABELS, Role, UserSummary, describePermissions, parseLeaf } from './admin.models';

const role = (id: string, permissions: string[], over: Partial<Role> = {}): Role => ({
  id, name: id, description: null, permissions, userCount: 0, system: false, concurrencyStamp: 's1', ...over,
});
const ROLES = [
  role('qtht', ['admin:users', 'admin:roles', 'admin:audit'], { system: true }),
  role('qltk', ['admin:users']),
  role('xemnk', ['admin:audit']),
  role('bgd', ['container.tp_monthly.view', 'container.tp_monthly.export', 'finance.fn_revenue.view', 'hr.wf_summary.view', 'hr.scope.all']),
  role('tdv', ['hr.wf_summary.view', 'hr.scope.own']),
];

const user = (over: Partial<UserSummary> = {}): UserSummary => ({
  id: 'u1', userName: 'tp.kythuat', fullName: 'Nguyễn Văn A', department: { code: 'KTVT', name: 'Kỹ thuật – Vật tư' },
  roles: [{ id: 'bgd', name: 'bgd' }, { id: 'tdv', name: 'tdv' }], status: 'active', mustChangePassword: false,
  lastLoginAt: null, concurrencyStamp: 's1', ...over,
});

describe('adminTargetReadOnly: đích có quyền admin:* mà mình không giữ vai trò hệ thống thì chỉ đọc (contract mục 6)', () => {
  const permsOf = (ids: string[]) => savedUserPermissions(user({ roles: ids.map(id => ({ id, name: id })) }), ROLES);

  it('tài khoản giữ vai trò hệ thống, mình không giữ: chỉ đọc', () => {
    strictEqual(adminTargetReadOnly(permsOf(['qtht']), false), true);
  });
  it('tài khoản chỉ có admin:users (không phải vai trò hệ thống): vẫn chỉ đọc', () => {
    strictEqual(adminTargetReadOnly(permsOf(['qltk']), false), true);
  });
  it('tài khoản chỉ có admin:audit: vẫn là quyền quản trị, chỉ đọc', () => {
    strictEqual(adminTargetReadOnly(permsOf(['xemnk', 'bgd']), false), true);
  });
  it('mình giữ vai trò hệ thống: sửa được', () => {
    strictEqual(adminTargetReadOnly(permsOf(['qtht']), true), false);
  });
  it('tài khoản thường (kể cả Ban Giám đốc): sửa được dù mình không giữ vai trò hệ thống', () => {
    strictEqual(adminTargetReadOnly(permsOf(['bgd', 'tdv']), false), false);
  });
  it('vai trò không còn trong danh sách thì không tính quyền', () => {
    strictEqual(adminTargetReadOnly(permsOf(['khong-co']), false), false);
  });
  it('vai trò có quyền admin:* (theo quyền đang lưu): chỉ đọc', () => {
    strictEqual(adminTargetReadOnly(ROLES[2].permissions, false), true);
    strictEqual(adminTargetReadOnly(ROLES[3].permissions, false), false);
  });
});

describe('sameUserContent: chỉ nhận stamp mới khi nội dung nghiệp vụ không đổi', () => {
  it('chỉ khác stamp, trạng thái, lần đăng nhập: trùng (nhận stamp)', () => {
    const b = user({ concurrencyStamp: 's2', status: 'disabled', lastLoginAt: '2026-12-17T01:00:00Z', mustChangePassword: true });
    strictEqual(sameUserContent(user(), b), true);
  });
  it('vai trò cùng tập nhưng khác thứ tự: trùng', () => {
    strictEqual(sameUserContent(user(), user({ roles: [{ id: 'tdv', name: 'tdv' }, { id: 'bgd', name: 'bgd' }] })), true);
  });
  it('người khác đổi họ tên: khác (nạp lại)', () => {
    strictEqual(sameUserContent(user(), user({ fullName: 'Nguyễn Văn B' })), false);
  });
  it('người khác đổi phòng ban, kể cả bỏ phòng: khác', () => {
    strictEqual(sameUserContent(user(), user({ department: { code: 'TCKT', name: 'Tài chính' } })), false);
    strictEqual(sameUserContent(user(), user({ department: null })), false);
  });
  it('người khác gỡ một vai trò: khác', () => {
    strictEqual(sameUserContent(user(), user({ roles: [{ id: 'bgd', name: 'bgd' }] })), false);
  });
  it('người khác thay vai trò nhưng giữ số lượng: khác', () => {
    strictEqual(sameUserContent(user(), user({ roles: [{ id: 'bgd', name: 'bgd' }, { id: 'qtht', name: 'qtht' }] })), false);
  });
});

describe('sameRoleContent', () => {
  const base = role('khaithac', ['container.tp_monthly.view', 'container.op_dwell.view'], { name: 'Khai thác', description: 'Phòng khai thác' });
  it('chỉ khác stamp và số tài khoản: trùng', () => {
    strictEqual(sameRoleContent(base, { ...base, concurrencyStamp: 's9', userCount: 4 }), true);
  });
  it('quyền cùng tập khác thứ tự: trùng', () => {
    strictEqual(sameRoleContent(base, { ...base, permissions: ['container.op_dwell.view', 'container.tp_monthly.view'] }), true);
  });
  it('mô tả null và rỗng coi như nhau', () => {
    strictEqual(sameRoleContent({ ...base, description: null }, { ...base, description: '' }), true);
  });
  it('đổi tên, mô tả hoặc quyền: khác', () => {
    strictEqual(sameRoleContent(base, { ...base, name: 'Khai thác cảng' }), false);
    strictEqual(sameRoleContent(base, { ...base, description: 'Khác' }), false);
    strictEqual(sameRoleContent(base, { ...base, permissions: ['container.tp_monthly.view'] }), false);
    strictEqual(sameRoleContent(base, { ...base, permissions: ['container.tp_monthly.view', 'finance.fn_revenue.view'] }), false);
  });
});

describe('temporaryPasswordMessage: 409 temporary_password hiện title của server (contract mục 6)', () => {
  it('có title: hiện đúng title', () => {
    const t = 'Có 2 tài khoản giữ vai trò này có mật khẩu do người không giữ vai trò hệ thống cấp.';
    strictEqual(temporaryPasswordMessage(t), t);
  });
  it('không có title hoặc title rỗng: câu dự phòng chỉ đường đặt lại mật khẩu', () => {
    strictEqual(temporaryPasswordMessage(null), TEMP_PASSWORD_FALLBACK);
    strictEqual(temporaryPasswordMessage('   '), TEMP_PASSWORD_FALLBACK);
  });
});

describe('tóm tắt quyền theo mã 3 cấp (contract v1.9 mục 4), không cần cây quyền', () => {
  it('đồng bộ ghi bằng tên hiển thị, không hiện mã thô', () => {
    const text = describePermissions(['admin:users', 'data.sync']);
    strictEqual(text, 'Quản trị: quản lý tài khoản · Dữ liệu: đồng bộ TOS, sửa kỳ ghi nhận');
  });
  it('đếm báo cáo được xem theo module; không có mã xuất nào thì ghi "chỉ xem"', () => {
    const text = describePermissions(['container.tp_monthly.view', 'container.tp_monthly.export', 'container.op_summary.view', 'roro.rr_units.view']);
    strictEqual(text, 'Container: 2 báo cáo · RoRo: 1 báo cáo, chỉ xem');
  });
  it('Nhân sự ghi kèm phạm vi', () => {
    strictEqual(describePermissions(['hr.wf_summary.view', 'hr.wf_headcount.export', 'hr.scope.own']), 'Nhân sự (chỉ phòng mình): 1 báo cáo');
    strictEqual(describePermissions(['hr.wf_summary.view', 'hr.scope.all']).startsWith('Nhân sự (mọi phòng)'), true);
  });
  it('mã cũ và mã lạ không được đếm', () => {
    strictEqual(describePermissions(['tab:throughput', 'data:sync', 'hr.scope.all']), 'Chưa có quyền nào');
  });
  it('parseLeaf chỉ nhận mã lá view/export, đúng hoa thường', () => {
    strictEqual(parseLeaf('container.tp_mix.export')?.report, 'tp_mix');
    strictEqual(parseLeaf('hr.scope.own'), null);
    strictEqual(parseLeaf('Container.tp_mix.view'), null);
    strictEqual(parseLeaf('container.tp_mix.detail'), null);
  });
  it('nhật ký có nhãn cho sync.tos, vessel.period và sync.schedule', () => {
    strictEqual(AUDIT_LABELS['sync.tos'], 'Đồng bộ TOS');
    strictEqual(AUDIT_LABELS['vessel.period'], 'Sửa kỳ ghi nhận chuyến tàu');
    strictEqual(AUDIT_LABELS['sync.schedule'], 'Sửa lịch đồng bộ tự động');
  });
});

describe('form tài khoản: chỉ phòng / chức vụ đang dùng, giữ giá trị hiện tại (contract v1.16 mục 18.3, 18.4)', () => {
  const DEPTS = [
    { code: 'KTCT', name: 'Khai thác cầu tàu', active: true },
    { code: 'CU', name: 'Phòng cũ', active: false },
    { code: 'KTB', name: 'Khai thác bãi', active: true },
    { code: 'XX', name: 'Ngừng khác', active: false },
  ];
  const codes = (xs: { code: string }[]) => xs.map(x => x.code);

  it('tạo mới: chỉ mục đang dùng, giữ thứ tự server', () => {
    deepStrictEqual(codes(assignableOptions(DEPTS, null)), ['KTCT', 'KTB']);
  });
  it('sửa: tài khoản đang ở phòng ngừng dùng thì vẫn thấy đúng phòng đó (không thấy phòng ngừng dùng khác)', () => {
    deepStrictEqual(codes(assignableOptions(DEPTS, 'CU')), ['KTCT', 'CU', 'KTB']);
  });
  it('sửa: giá trị hiện tại đang dùng thì không thêm gì', () => {
    deepStrictEqual(codes(assignableOptions(DEPTS, 'KTB')), ['KTCT', 'KTB']);
  });
  it('API cũ thiếu `active`: coi như đang dùng', () => {
    deepStrictEqual(codes(assignableOptions([{ code: 'A' }, { code: 'B', active: false }], null)), ['A']);
  });
  it('mã hiện tại không còn trong danh mục: không bịa ra mục', () => {
    deepStrictEqual(codes(assignableOptions(DEPTS, 'MAT')), ['KTCT', 'KTB']);
  });
});

describe('lọc danh sách tài khoản theo phòng, chức vụ (contract v1.16 mục 18.6)', () => {
  const u = (dept: string | null, pos: string | null) => ({
    department: dept ? { code: dept, name: dept } : null,
    position: pos ? { code: pos, name: pos } : null,
  });
  const f = (department = '', position = '', query = '') => ({ query, department, position });
  it('rỗng là không lọc', () => strictEqual(matchUser(u(null, null), 'x', f()), true));
  it('khớp đúng mã phòng, chức vụ; kết hợp được', () => {
    strictEqual(matchUser(u('KTB', 'TP'), '', f('KTB')), true);
    strictEqual(matchUser(u('KTB', 'TP'), '', f('KTCT')), false);
    strictEqual(matchUser(u('KTB', 'TP'), '', f('KTB', 'TP')), true);
    strictEqual(matchUser(u('KTB', 'NV'), '', f('KTB', 'TP')), false);
    strictEqual(matchUser(u(null, null), '', f('', 'TP')), false);
  });
  it('kết hợp với chuỗi tìm', () => {
    strictEqual(matchUser(u('KTB', 'TP'), 'nguyen van a tp.ktb', f('KTB', '', 'van a')), true);
    strictEqual(matchUser(u('KTB', 'TP'), 'nguyen van a tp.ktb', f('KTB', '', 'tran')), false);
  });
  it('sameUserContent phân biệt đổi chức vụ (để không ghép stamp mới với chức vụ cũ)', () => {
    const a = { fullName: 'A', department: null, roles: [], position: { code: 'TP', name: 'TP' } };
    strictEqual(sameUserContent(a, { ...a, position: { code: 'NV', name: 'NV' } }), false);
    strictEqual(sameUserContent(a, { ...a }), true);
  });
});

describe('vai trò đang gắn nhóm (contract v1.16 mục 18.5, role_in_group)', () => {
  it('thêm admin:* mới khi groupCount > 0 thì chặn', () => {
    strictEqual(roleInGroupBlocked({ permissions: ['container.tp_monthly.view'], groupCount: 2 }, new Set(['container.tp_monthly.view', 'admin:audit'])), true);
  });
  it('không gắn nhóm, hoặc không thêm admin:* mới: không chặn', () => {
    strictEqual(roleInGroupBlocked({ permissions: [], groupCount: 0 }, new Set(['admin:audit'])), false);
    strictEqual(roleInGroupBlocked({ permissions: [], groupCount: undefined }, new Set(['admin:audit'])), false);
    strictEqual(roleInGroupBlocked({ permissions: ['admin:audit'], groupCount: 1 }, new Set(['admin:audit'])), false);
    strictEqual(roleInGroupBlocked(null, new Set(['admin:audit'])), false);
  });
  it('trùng tên nhóm: không phân biệt hoa thường, CÓ phân biệt dấu (contract 18.5)', () => {
    strictEqual(sameGroupName('ca đêm', 'Ca Đêm'), true);
    strictEqual(sameGroupName(' Trực ca ', 'trực ca'), true);
    strictEqual(sameGroupName('Ca đêm', 'Cà đêm'), false);
    strictEqual(sameGroupName('Ca dem', 'Ca đêm'), false);
  });
  it('sameGroupContent bỏ qua thứ tự, phân biệt thành viên', () => {
    const g = { name: 'N', description: null, roles: [{ id: 'r1', name: 'R' }], members: [{ id: 'u1', userName: 'a', fullName: 'A', status: 'active' as const }] };
    strictEqual(sameGroupContent(g, { ...g, description: '' }), true);
    strictEqual(sameGroupContent(g, { ...g, members: [] }), false);
  });
});

describe('cài đặt bảo mật: miền từng trường (contract v1.16 mục 18.1)', () => {
  it('trong miền thì ra số; biên hai đầu hợp lệ', () => {
    strictEqual(parseSetting('sessionMinutes', '15'), 15);
    strictEqual(parseSetting('sessionMinutes', ' 480 '), 480);
    strictEqual(parseSetting('lockoutAttempts', '3'), 3);
    strictEqual(parseSetting('lockoutMinutes', '60'), 60);
  });
  it('ngoài miền, rỗng, thập phân, âm, chữ: câu lỗi', () => {
    for (const [f, v] of [['sessionMinutes', '14'], ['sessionMinutes', '481'], ['lockoutAttempts', '11'], ['lockoutMinutes', '4'],
      ['lockoutMinutes', ''], ['sessionMinutes', '30.5'], ['lockoutAttempts', '-3'], ['lockoutAttempts', 'năm']] as const) {
      strictEqual(typeof parseSetting(f, v), 'string', `${f}=${v}`);
    }
    strictEqual(parseSetting('lockoutAttempts', '2'), `Nhập số nguyên từ ${SETTINGS_RANGES.lockoutAttempts.min} đến 10 lần.`);
  });
});
