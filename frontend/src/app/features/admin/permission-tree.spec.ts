// Contract v1.9 mục 16, test #13: luật thuần của cây quyền tri-state.
// Chạy: npx esbuild src/app/features/admin/permission-tree.spec.ts --bundle --platform=node --format=esm --outfile=<tmp>/permission-tree.mjs
//       node --test <tmp>/permission-tree.mjs
import { deepStrictEqual, strictEqual } from 'node:assert/strict';
import { describe, it } from 'node:test';
import {
  PermModule, PermReport, PermissionTree, applyToggle, indexTree, leavesOf, missingScope, moduleCount, reportsOf, scopeOf, setScope,
  toPayload, toggleColumn, toggleGroup, treeChanges, triState, unknownCodes,
} from './permission-tree';

const report = (code: string, name: string, exportable = true): PermReport => ({
  code, name,
  permissions: [{ code: `${code}.view`, action: 'view' }, ...(exportable ? [{ code: `${code}.export`, action: 'export' }] : [])],
});

// Cắt gọn từ PermissionTreeDto của contract v1.9 mục 6, giữ đủ hình dạng: module 2 màn, module có phạm vi, module "Đang phát triển".
const TREE: PermissionTree = {
  actions: [
    { code: 'view', name: 'Xem', status: 'active' },
    { code: 'export', name: 'Xuất Excel', status: 'active' },
    { code: 'detail', name: 'Xem chi tiết', status: 'coming_soon' },
  ],
  modules: [
    {
      code: 'container', name: 'Container', status: 'active', scope: null,
      screens: [
        { code: 'throughput', name: 'Sản lượng', reports: [report('container.tp_summary', 'Chỉ tiêu và cảnh báo', false), report('container.tp_monthly', 'Sản lượng thông qua'), report('container.tp_mix', 'Cơ cấu sản lượng')] },
        { code: 'operations', name: 'Hiệu suất khai thác', reports: [report('container.op_summary', 'Chỉ tiêu và cảnh báo', false), report('container.op_dwell', 'Thời gian lưu bãi')] },
      ],
    },
    { code: 'bulk', name: 'Hàng rời', status: 'coming_soon', screens: [], scope: null },
    {
      code: 'hr', name: 'Nhân sự', status: 'active',
      screens: [{ code: 'workforce', name: 'Nhân sự', reports: [report('hr.wf_summary', 'Chỉ tiêu', false), report('hr.wf_headcount', 'Lao động khối khai thác')] }],
      scope: [{ code: 'hr.scope.all', name: 'Tất cả phòng ban' }, { code: 'hr.scope.own', name: 'Chỉ phòng mình' }],
    },
  ],
  groups: [
    { code: 'data', name: 'Dữ liệu', permissions: [{ code: 'data.sync', name: 'Đồng bộ TOS, sửa kỳ ghi nhận' }] },
    { code: 'admin', name: 'Quản trị', permissions: [{ code: 'admin:users', name: 'Quản lý tài khoản' }, { code: 'admin:roles', name: 'Quản lý vai trò' }] },
  ],
};
const IDX = indexTree(TREE);
const mod = (code: string) => TREE.modules.find(m => m.code === code) as PermModule;
const CONTAINER = mod('container');
const HR = mod('hr');
const BULK = mod('bulk');
const S = (...xs: string[]) => new Set(xs);
const sorted = (s: ReadonlySet<string>) => [...s].sort();

describe('tri-state cấp module và cấp màn', () => {
  const all = leavesOf(reportsOf(CONTAINER));
  it('module có 2 nút summary (chỉ view) + 3 báo cáo (view, export): 8 mã lá', () => {
    strictEqual(all.length, 8);
  });
  it('không mã nào: none; một phần: some; đủ: all', () => {
    strictEqual(triState(S(), all), 'none');
    strictEqual(triState(S('container.tp_monthly.view'), all), 'some');
    strictEqual(triState(new Set(all), all), 'all');
  });
  it('tick module đang none hoặc some: chọn mọi mã lá view và export của nhánh', () => {
    deepStrictEqual(sorted(toggleGroup(S(), all, IDX)), [...all].sort());
    deepStrictEqual(sorted(toggleGroup(S('container.tp_mix.view'), all, IDX)), [...all].sort());
  });
  it('bỏ module đang all: bỏ hết, không đụng module khác', () => {
    const start = new Set([...all, 'hr.wf_summary.view', 'data.sync']);
    deepStrictEqual(sorted(toggleGroup(start, all, IDX)), ['data.sync', 'hr.wf_summary.view']);
  });
  it('cấp màn chỉ chọn mã của màn đó', () => {
    const screen = leavesOf(CONTAINER.screens[1].reports);
    deepStrictEqual(sorted(toggleGroup(S(), screen, IDX)), ['container.op_dwell.export', 'container.op_dwell.view', 'container.op_summary.view']);
    strictEqual(triState(new Set(screen), all), 'some');
  });
  it('đếm "đã chọn / tổng" của module', () => {
    deepStrictEqual(moduleCount(S('container.tp_mix.view', 'hr.wf_summary.view'), CONTAINER), { on: 1, total: 8 });
  });
});

describe('Xem và Xuất Excel', () => {
  it('tick Xuất tự tick Xem cùng báo cáo', () => {
    deepStrictEqual(sorted(applyToggle(S(), ['container.tp_mix.export'], true, IDX)), ['container.tp_mix.export', 'container.tp_mix.view']);
  });
  it('bỏ Xem tự bỏ Xuất cùng báo cáo', () => {
    deepStrictEqual(sorted(applyToggle(S('container.tp_mix.view', 'container.tp_mix.export', 'container.tp_monthly.export', 'container.tp_monthly.view'), ['container.tp_mix.view'], false, IDX)),
      ['container.tp_monthly.export', 'container.tp_monthly.view']);
  });
  it('bỏ Xuất giữ Xem', () => {
    deepStrictEqual(sorted(applyToggle(S('container.tp_mix.view', 'container.tp_mix.export'), ['container.tp_mix.export'], false, IDX)), ['container.tp_mix.view']);
  });
  it('tick cả cột Xuất của module: mọi báo cáo có Xuất, kèm Xem; nút summary không có Xuất nên không được tick', () => {
    const col = leavesOf(reportsOf(CONTAINER), 'export');
    deepStrictEqual(sorted(toggleGroup(S(), col, IDX)), [
      'container.op_dwell.export', 'container.op_dwell.view', 'container.tp_mix.export', 'container.tp_mix.view', 'container.tp_monthly.export', 'container.tp_monthly.view',
    ]);
  });
  it('bỏ cả cột Xem của module: mất luôn mọi Xuất (không còn export thiếu view)', () => {
    const full = new Set(leavesOf(reportsOf(CONTAINER)));
    deepStrictEqual(sorted(toggleGroup(full, leavesOf(reportsOf(CONTAINER), 'view'), IDX)), []);
  });
  it('không bao giờ sinh export thiếu view, kể cả khi bấm lần lượt mọi ô', () => {
    let p: Set<string> = S();
    for (const c of IDX.order) p = applyToggle(p, [c], true, IDX);
    for (const c of IDX.order.filter(x => x.endsWith('.view'))) p = applyToggle(p, [c], false, IDX);
    strictEqual([...p].some(c => c.endsWith('.export')), false);
  });
});

describe('ô đầu cột Xuất Excel: một phần hoặc đủ thì bỏ hết, không bao giờ thêm Xem (CR7 chốt 17/12)', () => {
  const col = leavesOf(reportsOf(CONTAINER), 'export');
  // Kỹ thuật – Cơ giới: chỉ có màn Khai thác, đủ Xem và Xuất.
  const ktcg = S('container.op_summary.view', 'container.op_dwell.view', 'container.op_dwell.export');
  it('đang một phần: bấm là bỏ hết Xuất, giữ Xem, không thêm Xem màn khác', () => {
    strictEqual(triState(ktcg, col), 'some');
    deepStrictEqual(sorted(toggleColumn(ktcg, col, 'export', IDX)), ['container.op_dwell.view', 'container.op_summary.view']);
  });
  it('ca Kỹ thuật – Cơ giới (trước đây bấm 2 lần để gỡ Xuất thì bị thêm Xem 5 báo cáo Sản lượng): không mã mới nào, hết Xuất', () => {
    const once = toggleColumn(ktcg, col, 'export', IDX);
    strictEqual([...once].every(c => ktcg.has(c)), true);
    strictEqual([...once].some(c => c.endsWith('.export') || c.startsWith('container.tp_')), false);
  });
  it('đang không có gì: bấm chọn hết Xuất, kéo theo Xem', () => {
    deepStrictEqual(sorted(toggleColumn(S(), col, 'export', IDX)), sorted(toggleGroup(S(), col, IDX)));
  });
  it('đang đủ: bấm bỏ hết Xuất', () => {
    const full = new Set(leavesOf(reportsOf(CONTAINER)));
    strictEqual([...toggleColumn(full, col, 'export', IDX)].some(c => c.endsWith('.export')), false);
  });
  it('cột Xem giữ như cũ: một phần thì chọn hết Xem', () => {
    const view = leavesOf(reportsOf(CONTAINER), 'view');
    deepStrictEqual(sorted(toggleColumn(ktcg, view, 'view', IDX)).filter(c => c.endsWith('.view')), [...view].sort());
  });
});

describe('mục "Đang phát triển" không tick được', () => {
  it('module Hàng rời không có mã lá: tick module không thêm gì', () => {
    const codes = leavesOf(reportsOf(BULK));
    deepStrictEqual(codes, []);
    deepStrictEqual(sorted(toggleGroup(S(), codes, IDX)), []);
  });
  it('cột Xem chi tiết không có mã lá ở báo cáo nào', () => {
    deepStrictEqual(leavesOf(TREE.modules.flatMap(reportsOf), 'detail'), []);
  });
  it('mã không có trong cây (detail, bulk, mã cũ) bị bỏ qua khi tick', () => {
    deepStrictEqual(sorted(applyToggle(S(), ['container.tp_mix.detail', 'bulk.x.view', 'tab:throughput'], true, IDX)), []);
  });
});

describe('phạm vi Nhân sự (radio)', () => {
  it('không bao giờ có cả all và own', () => {
    const p = setScope(S('hr.scope.all'), HR, 'hr.scope.own');
    deepStrictEqual(sorted(p), ['hr.scope.own']);
    strictEqual(scopeOf(p, HR), 'hr.scope.own');
  });
  it('chọn "Không": bỏ phạm vi; mã lạ không thành phạm vi', () => {
    deepStrictEqual(sorted(setScope(S('hr.scope.own', 'hr.wf_summary.view'), HR, null)), ['hr.wf_summary.view']);
    deepStrictEqual(sorted(setScope(S(), HR, 'hr.scope.x')), []);
  });
  it('có báo cáo Nhân sự mà chưa chọn phạm vi: báo thiếu; chỉ có phạm vi thì hợp lệ', () => {
    deepStrictEqual(missingScope(S('hr.wf_summary.view'), TREE).map(m => m.code), ['hr']);
    deepStrictEqual(missingScope(S('hr.wf_summary.view', 'hr.scope.all'), TREE), []);
    deepStrictEqual(missingScope(S('hr.scope.own'), TREE), []);
  });
});

describe('payload gửi lên', () => {
  it('theo thứ tự cây (lá báo cáo, phạm vi, nhóm), không phụ thuộc thứ tự tick', () => {
    const p = S('admin:users', 'data.sync', 'hr.scope.all', 'hr.wf_summary.view', 'container.op_dwell.view', 'container.tp_summary.view');
    deepStrictEqual(toPayload(p, IDX), ['container.tp_summary.view', 'container.op_dwell.view', 'hr.wf_summary.view', 'hr.scope.all', 'data.sync', 'admin:users']);
  });
  it('mã không có trong cây không được gửi, và được liệt kê để báo người dùng', () => {
    const p = S('tab:throughput', 'container.tp_mix.view', 'data:sync');
    deepStrictEqual(toPayload(p, IDX), ['container.tp_mix.view']);
    deepStrictEqual(unknownCodes(p, IDX), ['tab:throughput', 'data:sync']);
  });
  it('mọi mã lá của cây nằm trong order đúng một lần', () => {
    strictEqual(new Set(IDX.order).size, IDX.order.length);
    strictEqual(IDX.order.length, 8 + 3 + 2 + 3); // Container, báo cáo Nhân sự, phạm vi, nhóm
  });
});

describe('tóm tắt thay đổi trước khi lưu', () => {
  it('ít báo cáo: ghi tên kèm thao tác; phạm vi và nhóm ghi riêng', () => {
    const before = S('container.tp_mix.view', 'hr.scope.own');
    const after = S('container.tp_mix.view', 'container.tp_mix.export', 'hr.scope.all', 'data.sync');
    deepStrictEqual(treeChanges(TREE, before, after), [
      'Container: thêm Cơ cấu sản lượng (xuất)',
      'Nhân sự, phạm vi: Chỉ phòng mình → Tất cả phòng ban',
      'Dữ liệu: thêm Đồng bộ TOS, sửa kỳ ghi nhận',
    ]);
  });
  it('nhiều báo cáo: chỉ ghi số báo cáo', () => {
    const after = new Set(leavesOf(reportsOf(CONTAINER)));
    deepStrictEqual(treeChanges(TREE, S(), after), ['Container: thêm 5 báo cáo']);
  });
  it('không đổi gì: rỗng', () => {
    deepStrictEqual(treeChanges(TREE, S('data.sync'), S('data.sync')), []);
  });
});
