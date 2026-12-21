// Chạy: npx esbuild src/app/features/admin/visibility.spec.ts --bundle --platform=node --format=esm --outfile=<tmp>/visibility.mjs
//       node --test <tmp>/visibility.mjs
import { deepStrictEqual, strictEqual } from 'node:assert/strict';
import { describe, it } from 'node:test';
import { computeVisibility, diffLabels, permissionsOf } from './visibility';

// Vai trò mẫu, contract v1.9 mục 4.5: mỗi báo cáo có view và export, nút "Chỉ tiêu" chỉ có view.
const all = (module: string, reports: string[], summary: string) => [
  `${module}.${summary}.view`, ...reports.flatMap(r => [`${module}.${r}.view`, `${module}.${r}.export`]),
];
const TP = all('container', ['tp_monthly', 'tp_mix', 'tp_lines', 'tp_calendar', 'tp_calls'], 'tp_summary');
const OP = all('container', ['op_productivity', 'op_vessel_time', 'op_occupancy', 'op_dwell', 'op_truck'], 'op_summary');
const RR = all('roro', ['rr_units', 'rr_tonnes', 'rr_calls', 'rr_mix', 'rr_operators'], 'rr_summary');
const FN = all('finance', ['fn_revenue', 'fn_unit'], 'fn_summary');
const WF = all('hr', ['wf_productivity', 'wf_headcount'], 'wf_summary');
const ROLES = [
  { id: 'qtht', permissions: ['admin:users', 'admin:roles', 'admin:audit', 'data.sync'] },
  { id: 'bgd', permissions: [...TP, ...OP, ...RR, ...FN, ...WF, 'hr.scope.all'] },
  { id: 'khaithac', permissions: [...TP, ...OP, ...RR] },
  { id: 'ktcg', permissions: OP },
  { id: 'tckt', permissions: FN },
  { id: 'nhansu', permissions: [...WF, 'hr.scope.all'] },
  { id: 'tdv', permissions: [...WF, 'hr.scope.own'] },
  { id: 'roro', permissions: ['roro.rr_units.view'] },
  { id: 'scopeOnly', permissions: ['hr.scope.all'] },
];

const see = (roleIds: string[], dept: string | null) => computeVisibility(permissionsOf(roleIds, ROLES), dept);

// Contract mục 9, cột "Thấy" (v1.7: Khai thác có thêm RoRo). Thứ tự màn theo mục 4.2.
describe('6 tài khoản demo khớp cột "Thấy" của contract mục 9', () => {
  it('admin: chỉ các trang quản trị', () => {
    deepStrictEqual(see(['qtht'], null), { tabs: [], modules: [], workforceScope: null, admin: ['users', 'roles', 'audit'], needsDepartment: false, sync: true, targets: false });
  });
  it('bgd: 5 màn, lương mọi phòng', () => {
    deepStrictEqual(see(['bgd'], null), {
      tabs: ['overview', 'throughput', 'roro', 'operations', 'workforce', 'finance'], modules: ['container', 'roro', 'finance', 'hr'], workforceScope: 'all', admin: [], needsDepartment: false, sync: false, targets: false,
    });
  });
  it('tp.khaithac: overview, throughput, operations, workforce (KTCT)', () => {
    deepStrictEqual(see(['khaithac', 'tdv'], 'KTCT'), {
      tabs: ['overview', 'throughput', 'roro', 'operations', 'workforce'], modules: ['container', 'roro', 'hr'], workforceScope: 'own', admin: [], needsDepartment: false, sync: false, targets: false,
    });
  });
  it('tp.kythuat: overview, operations, workforce (KTVT)', () => {
    deepStrictEqual(see(['ktcg', 'tdv'], 'KTVT'), {
      tabs: ['overview', 'operations', 'workforce'], modules: ['container', 'hr'], workforceScope: 'own', admin: [], needsDepartment: false, sync: false, targets: false,
    });
  });
  it('tp.taichinh: overview, finance, workforce (TCKT)', () => {
    deepStrictEqual(see(['tckt', 'tdv'], 'TCKT'), {
      tabs: ['overview', 'workforce', 'finance'], modules: ['finance', 'hr'], workforceScope: 'own', admin: [], needsDepartment: false, sync: false, targets: false,
    });
  });
  it('nhansu: overview, workforce (mọi phòng)', () => {
    deepStrictEqual(see(['nhansu'], 'HCNS'), { tabs: ['overview', 'workforce'], modules: ['hr'], workforceScope: 'all', admin: [], needsDepartment: false, sync: false, targets: false });
  });
});

describe('quy tắc biên của contract mục 4', () => {
  it('"chỉ phòng mình" mà chưa có phòng: không thấy Nhân sự, không có Tổng quan, báo cần phòng ban', () => {
    deepStrictEqual(see(['tdv'], null), { tabs: [], modules: [], workforceScope: null, admin: [], needsDepartment: true, sync: false, targets: false });
  });
  it('có cả all và own: phạm vi là all, nhưng vẫn cần phòng ban như server validate', () => {
    const v = see(['nhansu', 'tdv'], null);
    strictEqual(v.workforceScope, 'all');
    deepStrictEqual(v.tabs, ['overview', 'workforce']);
    strictEqual(v.needsDepartment, true);
  });
  it('có cả all và own, đã có phòng ban: phạm vi vẫn là all, không báo cần phòng ban', () => {
    deepStrictEqual(see(['nhansu', 'tdv'], 'KTVT'), {
      tabs: ['overview', 'workforce'], modules: ['hr'], workforceScope: 'all', admin: [], needsDepartment: false, sync: false, targets: false,
    });
  });
  it('không vai trò nào: không thấy gì', () => {
    deepStrictEqual(see([], 'KTVT'), { tabs: [], modules: [], workforceScope: null, admin: [], needsDepartment: false, sync: false, targets: false });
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

describe('v1.9: màn suy từ mã lá', () => {
  it('chỉ một báo cáo RoRo: thấy RoRo và Tổng quan, module roro, không thấy Sản lượng', () => {
    const v = see(['roro'], null);
    deepStrictEqual(v.tabs, ['overview', 'roro']);
    deepStrictEqual(v.modules, ['roro']);
  });
  it('chỉ có phạm vi Nhân sự, không báo cáo nào: không mở màn nào', () => {
    deepStrictEqual(see(['scopeOnly'], null).tabs, []);
  });
  it('chỉ có export mà không có view (không tạo được qua API): không mở màn', () => {
    deepStrictEqual(computeVisibility(new Set(['container.tp_mix.export']), null).tabs, []);
  });
  it('v1.20: gate.* mở màn gate, xếp sau opr_period và trước workforce, finance', () => {
    const v = computeVisibility(new Set(['opr.pd_summary.view', 'gate.gt_summary.view', 'finance.fn_summary.view', 'hr.wf_summary.view', 'hr.scope.all']), null);
    deepStrictEqual(v.tabs, ['overview', 'opr_period', 'gate', 'workforce', 'finance']);
    deepStrictEqual(v.modules, ['opr', 'gate', 'finance', 'hr']);
    deepStrictEqual(computeVisibility(new Set(['gate.gt_trucks.export']), null).tabs, []);
  });
  it('v1.21: chỉ gate.scan thì mở tab gate, không mở Tổng quan', () => {
    const v = computeVisibility(new Set(['gate.scan']), null);
    deepStrictEqual(v.tabs, ['gate']);
    deepStrictEqual(v.modules, ['gate']);
  });
  it('v1.21: gate.scan kèm màn khác: gate xếp trước workforce, finance, có Tổng quan', () => {
    const v = computeVisibility(new Set(['gate.scan', 'finance.fn_summary.view']), null);
    deepStrictEqual(v.tabs, ['overview', 'gate', 'finance']);
    deepStrictEqual(v.modules, ['gate', 'finance']);
  });
  it('v1.21: gate.gt_history.view mở tab gate kèm Tổng quan', () => {
    deepStrictEqual(computeVisibility(new Set(['gate.gt_history.view', 'gate.scan']), null).tabs, ['overview', 'gate']);
  });
  it('mã cũ tab:* không còn mở màn nào', () => {
    deepStrictEqual(computeVisibility(new Set(['tab:throughput', 'tab:workforce:all']), null).tabs, []);
  });
});

describe('diffLabels', () => {
  it('liệt kê phần thêm và phần mất', () => {
    deepStrictEqual(diffLabels(['Tổng quan', 'Sản lượng'], ['Tổng quan', 'Tài chính']), { added: ['Tài chính'], removed: ['Sản lượng'] });
  });
});
