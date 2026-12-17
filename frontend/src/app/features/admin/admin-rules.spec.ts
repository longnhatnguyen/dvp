// Chạy: npx esbuild src/app/features/admin/admin-rules.spec.ts --bundle --platform=node --format=esm --outfile=<tmp>/admin-rules.mjs
//       node --test <tmp>/admin-rules.mjs
import { strictEqual } from 'node:assert/strict';
import { describe, it } from 'node:test';
import {
  TEMP_PASSWORD_FALLBACK, adminTargetReadOnly, sameRoleContent, sameUserContent, savedUserPermissions, temporaryPasswordMessage,
} from './admin-rules';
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
