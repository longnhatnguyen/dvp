// Chạy: npx esbuild src/app/features/admin/visibility.spec.ts --bundle --platform=node --format=esm --outfile=<tmp>/visibility.mjs
//       node --test <tmp>/visibility.mjs
import { deepStrictEqual, strictEqual } from 'node:assert/strict';
import { describe, it } from 'node:test';
import { computeVisibility, diffLabels, permissionsOf } from './visibility';

// Vai trò mẫu, contract mục 4.
const ROLES = [
  { id: 'qtht', permissions: ['admin:users', 'admin:roles', 'admin:audit', 'data:sync'] }, // data:sync từ v1.4
  { id: 'bgd', permissions: ['tab:throughput', 'tab:operations', 'tab:finance', 'tab:workforce:all'] },
  { id: 'khaithac', permissions: ['tab:throughput', 'tab:operations'] },
  { id: 'ktcg', permissions: ['tab:operations'] },
  { id: 'tckt', permissions: ['tab:finance'] },
  { id: 'nhansu', permissions: ['tab:workforce:all'] },
  { id: 'tdv', permissions: ['tab:workforce:own'] },
];

const see = (roleIds: string[], dept: string | null) => computeVisibility(permissionsOf(roleIds, ROLES), dept);

// Contract mục 9, cột "Thấy". Thứ tự màn theo quy tắc của mục 4.
describe('6 tài khoản demo khớp cột "Thấy" của contract mục 9', () => {
  it('admin: chỉ các trang quản trị', () => {
    deepStrictEqual(see(['qtht'], null), { tabs: [], workforceScope: null, admin: ['users', 'roles', 'audit'], needsDepartment: false, sync: true });
  });
  it('bgd: 5 màn, lương mọi phòng', () => {
    deepStrictEqual(see(['bgd'], null), {
      tabs: ['overview', 'throughput', 'operations', 'workforce', 'finance'], workforceScope: 'all', admin: [], needsDepartment: false, sync: false,
    });
  });
  it('tp.khaithac: overview, throughput, operations, workforce (KTCT)', () => {
    deepStrictEqual(see(['khaithac', 'tdv'], 'KTCT'), {
      tabs: ['overview', 'throughput', 'operations', 'workforce'], workforceScope: 'own', admin: [], needsDepartment: false, sync: false,
    });
  });
  it('tp.kythuat: overview, operations, workforce (KTVT)', () => {
    deepStrictEqual(see(['ktcg', 'tdv'], 'KTVT'), {
      tabs: ['overview', 'operations', 'workforce'], workforceScope: 'own', admin: [], needsDepartment: false, sync: false,
    });
  });
  it('tp.taichinh: overview, finance, workforce (TCKT)', () => {
    deepStrictEqual(see(['tckt', 'tdv'], 'TCKT'), {
      tabs: ['overview', 'workforce', 'finance'], workforceScope: 'own', admin: [], needsDepartment: false, sync: false,
    });
  });
  it('nhansu: overview, workforce (mọi phòng)', () => {
    deepStrictEqual(see(['nhansu'], 'HCNS'), { tabs: ['overview', 'workforce'], workforceScope: 'all', admin: [], needsDepartment: false, sync: false });
  });
});

describe('quy tắc biên của contract mục 4', () => {
  it('"chỉ phòng mình" mà chưa có phòng: không thấy Nhân sự, không có Tổng quan, báo cần phòng ban', () => {
    deepStrictEqual(see(['tdv'], null), { tabs: [], workforceScope: null, admin: [], needsDepartment: true, sync: false });
  });
  it('có cả all và own: phạm vi là all, nhưng vẫn cần phòng ban như server validate', () => {
    const v = see(['nhansu', 'tdv'], null);
    strictEqual(v.workforceScope, 'all');
    deepStrictEqual(v.tabs, ['overview', 'workforce']);
    strictEqual(v.needsDepartment, true);
  });
  it('có cả all và own, đã có phòng ban: phạm vi vẫn là all, không báo cần phòng ban', () => {
    deepStrictEqual(see(['nhansu', 'tdv'], 'KTVT'), {
      tabs: ['overview', 'workforce'], workforceScope: 'all', admin: [], needsDepartment: false, sync: false,
    });
  });
  it('không vai trò nào: không thấy gì', () => {
    deepStrictEqual(see([], 'KTVT'), { tabs: [], workforceScope: null, admin: [], needsDepartment: false, sync: false });
  });
  it('vai trò không tồn tại thì bị bỏ qua', () => {
    deepStrictEqual(see(['khong-co'], null).tabs, []);
  });
  it('quản trị cộng màn số liệu: có cả hai', () => {
    const v = see(['qtht', 'ktcg'], null);
    deepStrictEqual(v.tabs, ['overview', 'operations']);
    deepStrictEqual(v.admin, ['users', 'roles', 'audit']);
  });
});

describe('diffLabels', () => {
  it('liệt kê phần thêm và phần mất', () => {
    deepStrictEqual(diffLabels(['Tổng quan', 'Sản lượng'], ['Tổng quan', 'Tài chính']), { added: ['Tài chính'], removed: ['Sản lượng'] });
  });
});
