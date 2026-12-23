import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import type { LiveDto, LiveTrucks, LiveVessel, Report } from '../../core/models';
import { type Me, canEditTargets, canOpen, homePath, openableScreens, requirementLabel, requirementOf, safeReturnUrl } from '../../core/auth-rules';
import { tabOfReport, favoriteTabs } from '../../core/personal-rules';
import { computeVisibility } from '../admin/visibility';
import { OPS_MODULES, opsTab, tabPath, visibleModules } from '../../core/tabs';
import { buildChartOption } from '../../shared/chart-options';
import { isRanked, meterView } from '../../shared/report-rules';
import { buildTable } from '../../shared/report-table';
import {
  asOfText, changedCells, clockText, dischargeShare, legProgress, compareLead, timeInText, truckLevel, truckMatches, plateText, containerText, operationName, emptyTargets, liveIsEmpty, minutesText, normalizeTargets, parseTarget, targetText, trucksTable, vesselBadge,
  vesselProgress, vesselsTable, yearTotal,
} from './ops-rules';

// Bảng màu tối giản cho chart-options (chỉ cần đủ trường).
const P = {
  dark: false, surface: '#ffffff', ink: '#191919', inkMuted: '#5f6368', grid: '#e7e7e7', axis: '#c2c2c2',
  series: ['#257de0', '#f47230'], compare: '#5f6368', status: { good: '#0aac23', warning: '#fbb315', critical: '#dc3c3d' },
  positive: '#257de0', negative: '#ec4647', total: '#0f4a96', sequential: ['#cce3fd'],
};

function report(p: Partial<Report>): Report {
  return { id: 'x', title: 'T', subtitle: null, kind: 'bar', unit: '', format: 'number', decimals: 0, categories: [], series: [], ...p };
}

// ----- Đúng DTO contract v1.19 mục 20.4 -----
const VESSEL_OPC: LiveVessel = {
  shipKey: 'K1', shipId: 'SITC HAI PHONG', voyage: '2612N', operator: 'SITC', berth: '1', berthDate: '2026-12-21T05:10:00+07:00',
  lastMove: '2026-12-21T08:55:00+07:00', discharged: 470, loaded: 180, total: null, remaining: null, productivity: 27.6, norm: 25, status: 'ok',
};
const VESSEL_RORO: LiveVessel = {
  ...VESSEL_OPC, shipKey: 'K2', shipId: 'MORNING LILY', operator: 'EUKOR', berth: '4', discharged: 500, loaded: 80, total: 820, remaining: 240,
  productivity: 68.5, norm: 60, status: 'ok',
};
const TRUCKS: LiveTrucks = {
  thresholdMinutes: 30, total: 2, showPlate: true,
  rows: [
    { truckNo: '15C-348.21', operation: 'LAYNGUYEN', cntrNo: 'SITU1234567', location: 'B2-04-03-2', equipment: 'RTG04', timeIn: '2026-12-21T08:02:00+07:00', minutes: 58 },
    { truckNo: '15H-019.84', operation: 'HABAI', cntrNo: 'TGHU7654321', location: 'C1', equipment: '', timeIn: '2026-12-21T08:10:00+07:00', minutes: 125 },
  ],
};

describe('Hiện tại: dòng thời gian, trống', () => {
  test('"Số liệu lúc HH:mm dd/MM" theo giờ Việt Nam; chưa đồng bộ thì nói rõ', () => {
    assert.equal(asOfText('2026-12-21T09:00:00+07:00'), 'Số liệu lúc 09:00 21/12');
    assert.equal(asOfText('2026-12-21T02:05:00Z'), 'Số liệu lúc 09:05 21/12');
    assert.equal(asOfText(null), 'Chưa đồng bộ');
  });

  test('Trống khi chưa đồng bộ (mọi số null, mảng rỗng); có tàu hoặc có xe thì không trống', () => {
    const empty: LiveDto = { tab: 'opc_now', asOf: null, lastSyncAt: null, kpis: [], vessels: [], trucks: { ...TRUCKS, rows: [], total: 0 }, reports: [] };
    assert.equal(liveIsEmpty(empty), true);
    assert.equal(liveIsEmpty({ ...empty, vessels: [VESSEL_OPC] }), false);
    assert.equal(liveIsEmpty({ ...empty, trucks: TRUCKS }), false);
    assert.equal(liveIsEmpty({ ...empty, reports: [report({ kind: 'gauge', series: [{ name: 'Tỷ lệ', role: 'actual', data: [null] }] })] }), true);
  });
});

describe('Thẻ tàu', () => {
  test('Tàu container không có tổng: không có % tiến độ, không có thanh giả', () => {
    const p = vesselProgress(VESSEL_OPC);
    assert.equal(p.done, 650);
    assert.equal(p.total, null);
    assert.equal(p.pct, null);
    assert.equal(p.dischargedPct, null);
  });

  test('Tàu RoRo: tiến độ = (nhập + xuất) ÷ tổng; hai phần cộng không quá 100%', () => {
    const p = vesselProgress(VESSEL_RORO);
    assert.equal(p.done, 580);
    assert.equal(Math.round(p.pct! * 10) / 10, 70.7);
    const over = vesselProgress({ discharged: 90, loaded: 30, total: 100 });
    assert.equal(over.dischargedPct, 90);
    assert.equal(over.loadedPct, 10);
  });

  test('Nhãn Đạt/Chậm luôn có chữ; thiếu định mức ghi "Chưa nhập định mức"', () => {
    assert.deepEqual(vesselBadge({ status: 'ok', norm: 25, productivity: 27 }), { tone: 'good', label: 'Đạt định mức' });
    assert.equal(vesselBadge({ status: 'slow', norm: 25, productivity: 20 }).tone, 'critical');
    assert.equal(vesselBadge({ status: 'none', norm: null, productivity: 20 }).label, 'Chưa nhập định mức');
    assert.equal(vesselBadge({ status: 'none', norm: 25, productivity: null }).label, 'Chưa đủ số để tính');
  });

  test('Bảng tàu: cột Tổng, Còn lại chỉ khi có tàu có tổng', () => {
    assert.ok(!vesselsTable([VESSEL_OPC], 'cont', 'moves/h').columns.some(c => c.label === 'Tổng'));
    const t = vesselsTable([VESSEL_RORO], 'xe', 'xe/h');
    const i = t.columns.findIndex(c => c.label === 'Còn lại');
    assert.equal(t.rows[0][i].raw, 240);
  });
});

describe('Xe quá chuẩn', () => {
  test('Có quyền biển số: cột "Biển số" đứng đầu; không có quyền: không có cột (kể cả Excel)', () => {
    assert.equal(trucksTable(TRUCKS).columns[0].label, 'Biển số');
    const hidden = trucksTable({ ...TRUCKS, showPlate: false, rows: TRUCKS.rows.map(r => ({ ...r, truckNo: null })) });
    assert.ok(!hidden.columns.some(c => c.label === 'Biển số'));
    assert.ok(!hidden.rows.some(r => r.some(c => c.raw === '15C-348.21')));
  });

  test('Thời gian trong cảng: phút, hoặc giờ + phút; Excel giữ số phút', () => {
    assert.equal(minutesText(58), '58 phút');
    assert.equal(minutesText(125), '2 giờ 5 phút');
    assert.equal(minutesText(180), '3 giờ');
    assert.equal(minutesText(1440 * 3 + 250), '3 ngày 4 giờ');
    assert.equal(minutesText(1440 * 447 + 30), '447 ngày');
    assert.equal(minutesText(null), '—');
    const last = trucksTable(TRUCKS).rows[1].at(-1)!;
    assert.equal(last.raw, 125);
  });
});

describe('Kind mới của biểu đồ', () => {
  const plan = report({
    id: 'opc_pd_plan', kind: 'plan-vs-actual', unit: 'TEU', categories: ['T1', 'T2', 'T3'],
    series: [
      { name: 'Thực tế', role: 'actual', data: [1600, 1750, null] },
      { name: 'Kế hoạch', role: 'plan', data: [1500, null, null] },
      { name: '% hoàn thành', role: 'ratio', data: [106.7, null, null], unit: '%', format: 'percent', decimals: 1 },
    ],
  });

  test('plan-vs-actual: cột thực tế và kế hoạch trên MỘT trục; % hoàn thành không vẽ trục phải', () => {
    const o = buildChartOption(plan, P as never) as { yAxis: unknown; series: { type: string; name: string }[] };
    assert.ok(!Array.isArray(o.yAxis), 'chỉ một trục giá trị');
    assert.deepEqual(o.series.map(s => s.name), ['Thực tế', 'Kế hoạch']);
    assert.ok(o.series.every(s => s.type === 'bar'));
  });

  test('plan-vs-actual: kế hoạch null giữ null (không vẽ 0 giả); bảng có cột % hoàn thành', () => {
    const o = buildChartOption(plan, P as never) as { series: { data: { value: number | null }[] }[] };
    assert.equal(o.series[1].data[1].value, null);
    const t = buildTable(plan);
    assert.deepEqual(t.columns.map(c => c.label), ['Tháng', 'Thực tế', 'Kế hoạch', '% hoàn thành']);
    assert.equal(t.rows.length, 2);
    assert.equal(t.rows[0][3].text, '106,7%');
    assert.equal(t.rows[1][2].text, '—');
  });

  test('bar: đường định mức từ thresholds (không có severity); không có định mức thì không có đường', () => {
    const r = report({
      id: 'opc_now_compare_bph', unit: 'moves/h', decimals: 1, categories: ['Hiện tại', 'BQ tuần'],
      series: [{ name: 'Năng suất', role: 'actual', data: [26.8, 25.2] }], thresholds: [{ label: 'Định mức', value: 25 }],
    });
    const o = buildChartOption(r, P as never) as { series: { markLine?: { data: { yAxis: number }[] } }[] };
    assert.equal(o.series[0].markLine?.data[0].yAxis, 25);
    const none = buildChartOption({ ...r, thresholds: [] }, P as never) as { series: { markLine?: unknown }[] };
    assert.equal(none.series[0].markLine, undefined);
    assert.equal(buildTable(r).columns[0].label, 'Hạng mục');
  });

  test('donut: tối đa 4 phần vẽ vành khuyên, nhiều hơn vẽ thanh xếp hạng; bảng có Tỷ trọng', () => {
    const r = report({
      id: 'opc_pd_cy', kind: 'donut', unit: 'lần', categories: ['Qua bãi (CY)', 'Giao thẳng (Shipside)', 'Khác'],
      series: [{ name: 'Lần tác nghiệp', role: 'actual', data: [1980, 400, null] }],
    });
    assert.equal(isRanked(r), false);
    assert.ok(buildChartOption(r, { ...P, series: ['#1', '#2', '#3'] } as never));
    assert.equal(isRanked({ ...r, categories: ['a', 'b', 'c', 'd', 'e'] }), true);
    const t = buildTable(r);
    assert.equal(t.rows.length, 2);
    assert.equal(t.rows[0][2].text, '83,2%');
  });

  test('gauge: tỷ lệ 1 số + các dòng số; thiếu sức chứa thì tỷ lệ null, vẫn có số xe', () => {
    const r = report({
      id: 'opr_now_occupancy', kind: 'gauge', format: 'percent', decimals: 1, unit: '%', title: 'Tỷ lệ lấp đầy bãi ô tô',
      series: [{ name: 'Tỷ lệ', role: 'actual', data: [null] }, { name: 'Xe trong bãi', role: 'table', data: [1722], unit: 'xe' }],
    });
    const m = meterView(r);
    assert.equal(m.value, null);
    assert.equal(m.width, 0);
    assert.deepEqual(m.rows, [{ name: 'Xe trong bãi', value: 1722, unit: 'xe', decimals: 0 }]);
    assert.equal(buildChartOption(r, P as never), null);
    const over = meterView({ ...r, series: [{ name: 'Tỷ lệ', role: 'actual', data: [112.5] }] });
    assert.equal(over.width, 100);
    assert.equal(over.over, true);
    assert.deepEqual(buildTable(r).rows.map(x => x[1].text), ['—', '1.722 xe']);
  });
});

describe('Kế hoạch và định mức: ô nhập', () => {
  test('Trống là null (xoá); nhận "12.500", "25,5", "12500.75"', () => {
    assert.deepEqual(parseTarget(''), { value: null, error: null });
    assert.deepEqual(parseTarget('12.500'), { value: 12500, error: null });
    assert.deepEqual(parseTarget('25,5'), { value: 25.5, error: null });
    assert.deepEqual(parseTarget('1.250,75'), { value: 1250.75, error: null });
    assert.deepEqual(parseTarget('12500.75'), { value: 12500.75, error: null });
  });

  test('Sai luật 20.5: âm, quá 10.000.000, quá 2 chữ số thập phân, chữ', () => {
    assert.ok(parseTarget('-1').error);
    assert.ok(parseTarget('10000001').error);
    assert.equal(parseTarget('10.000.000').error, null);
    assert.ok(parseTarget('1,255').error);
    assert.ok(parseTarget('abc').error);
    assert.ok(parseTarget('12,5.5').error);
    assert.ok(parseTarget('1.25,5').error);
  });

  test('Hiển thị lại số đã lưu; tổng năm; đếm ô đổi', () => {
    assert.equal(targetText(12500), '12.500');
    assert.equal(targetText(25.5), '25,5');
    assert.equal(targetText(null), '');
    assert.equal(yearTotal([null, null]), null);
    assert.equal(yearTotal([100, null, 50]), 150);
    const saved = emptyTargets(2026);
    const draft = normalizeTargets({ ...saved, plans: { ...saved.plans, container_teu_plan: [11500] }, norms: { ...saved.norms, gate_minutes: 30 } });
    assert.equal(draft.plans.container_teu_plan.length, 12);
    assert.equal(changedCells(saved, draft), 2);
  });
});

describe('Quyền, menu, đường dẫn (20.2, 20.5, 20.6)', () => {
  const base: Me = { userName: 'u', fullName: 'U', department: null, roles: [], mustChangePassword: false, tabs: [], workforceScope: null, admin: [] };
  const bgd: Me = {
    ...base, tabs: ['overview', 'throughput', 'roro', 'operations', 'opc_now', 'opc_period', 'opr_now', 'opr_period'],
    modules: ['container', 'roro', 'opc', 'opr'], permissions: ['opc.now_summary.view', 'opr.now_summary.view'],
  };
  const admin: Me = { ...base, admin: ['users'], permissions: ['admin:users', 'data.targets'], modules: [] };
  const viewer: Me = { ...base, tabs: ['opc_now'], modules: ['opc'], permissions: ['opc.now_summary.view'] };

  test('Menu: 2 mục Điều hành sau RoRo theo me.modules', () => {
    assert.deepEqual(visibleModules(bgd.tabs, bgd.modules).map(m => m.key), ['overview', 'opc', 'opr']);
    assert.deepEqual(visibleModules(viewer.tabs, viewer.modules).map(m => m.key), ['opc']);
  });

  test('Đường dẫn của màn Hiện tại / Định kỳ; tab đòi đúng quyền', () => {
    assert.equal(tabPath(opsTab('opc', 'now')), '/dieu-hanh/container/hien-tai');
    assert.equal(tabPath(opsTab('opr', 'period')), '/dieu-hanh/o-to/dinh-ky');
    assert.deepEqual(OPS_MODULES.map(m => m.module), ['opc', 'opr']);
    assert.deepEqual(requirementOf('/dieu-hanh/o-to/hien-tai'), { kind: 'tab', tab: 'opr_now' });
    assert.equal(canOpen(viewer, '/dieu-hanh/container/hien-tai'), true);
    assert.equal(canOpen(viewer, '/dieu-hanh/container/dinh-ky'), false);
    assert.equal(safeReturnUrl('/dieu-hanh/container/dinh-ky?period=week'), '/dieu-hanh/container/dinh-ky?period=week');
  });

  test('Trang đầu của người chỉ có Điều hành là màn Điều hành', () => {
    assert.equal(homePath(viewer), '/dieu-hanh/container/hien-tai');
  });

  test('Kế hoạch và định mức: cần data.targets; nhãn cho "không còn quyền xem …"', () => {
    assert.equal(canEditTargets(admin), true);
    assert.equal(canEditTargets(bgd), false);
    assert.equal(canOpen(admin, '/quan-tri/ke-hoach'), true);
    assert.equal(canOpen(bgd, '/quan-tri/ke-hoach'), false);
    assert.equal(requirementLabel(requirementOf('/quan-tri/ke-hoach')), 'Kế hoạch và định mức');
    assert.ok(openableScreens(admin).some(s => s.path === '/quan-tri/ke-hoach'));
    // Chỉ có data.targets: trang đầu là màn này.
    assert.equal(homePath({ ...admin, admin: [], permissions: ['data.targets'] }), '/quan-tri/ke-hoach');
  });
});

describe('Chốt 21/12: id có tiền tố module, Yêu thích, xem trước quyền', () => {
  test('tabOfReport: opc_now_* → opc_now, opr_pd_* → opr_period; *_summary là null', () => {
    assert.equal(tabOfReport('opc_now_compare_bph'), 'opc_now');
    assert.equal(tabOfReport('opc_pd_plan'), 'opc_period');
    assert.equal(tabOfReport('opr_now_occupancy'), 'opr_now');
    assert.equal(tabOfReport('opr_pd_makers'), 'opr_period');
    assert.equal(tabOfReport('opc_pd_summary'), null);
    assert.equal(tabOfReport('tp_lines'), 'throughput');
    assert.deepEqual(favoriteTabs(['opr_pd_plan', 'opc_pd_plan', 'opc_now_vessels'], ['opc_now', 'opc_period']), ['opc_period', 'opc_now']);
  });

  test('Xem trước: mã opc/opr ra màn và module; data.targets ra Kế hoạch và định mức', () => {
    const v = computeVisibility(new Set(['opc.now_vessels.view', 'opr.pd_plan.view', 'roro.rr_units.view', 'data.targets']), null);
    assert.deepEqual(v.tabs, ['overview', 'roro', 'opc_now', 'opr_period']);
    assert.deepEqual(v.modules, ['roro', 'opc', 'opr']);
    assert.equal(v.targets, true);
    assert.equal(computeVisibility(new Set(['opc.scope.plate']), null).tabs.length, 0);
  });
});

describe('Xe trong cảng: mức tô màu, lọc, giờ vào cổng', () => {
  test('truckLevel theo chuẩn, 2 giờ, 24 giờ; thiếu chuẩn không có mức quá chuẩn', () => {
    assert.equal(truckLevel(40, 30), 'over');
    assert.equal(truckLevel(40, null), 'ok');
    assert.equal(truckLevel(121, 30), 'long');
    assert.equal(truckLevel(1440, null), 'day');
  });
  test('truckMatches: các mức thời gian không chồng nhau', () => {
    assert.equal(truckMatches(120, 'short'), true);
    assert.equal(truckMatches(121, 'long'), true);
    assert.equal(truckMatches(1440, 'long'), false);
    assert.equal(truckMatches(1440, 'day'), true);
    assert.equal(truckMatches(1440, 'all'), true);
  });
  test('biển số, số container, mã tác nghiệp hiện dạng đọc được; dạng lạ giữ nguyên', () => {
    assert.equal(plateText('34H03310'), '34H-033.10');
    assert.equal(plateText('15C-111.11'), '15C-111.11');
    assert.equal(containerText('MSKU4570270'), 'MSKU 457027-0');
    assert.equal(containerText('ABC'), 'ABC');
    assert.equal(operationName('HBAI'), 'Hạ bãi');
    assert.equal(operationName('XXXX'), 'XXXX');
  });

  test('timeInText thêm năm khi khác năm mốc số liệu', () => {
    assert.equal(timeInText('2025-03-01T02:00:00Z', '2026-12-21T02:00:00Z'), '09:00 01/03/2025');
    assert.equal(timeInText('2026-03-01T02:00:00Z', '2026-12-21T02:00:00Z'), '09:00 01/03');
  });
});

describe('Thẻ so sánh: dòng chốt', () => {
  const r = (id: string, data: (number | null)[], norm?: number) => ({
    id, title: '', subtitle: null, kind: 'bar', unit: '', format: 'number', decimals: 1,
    categories: ['Hiện tại', 'BQ tuần', 'BQ tháng', 'BQ quý', 'BQ năm'], series: [{ name: 'Giá trị', role: 'actual', data }],
    thresholds: norm == null ? null : [{ label: 'Định mức', value: norm }],
  }) as unknown as Report;
  test('năng suất thấp hơn BQ tháng là xấu', () => {
    assert.deepEqual(compareLead(r('opc_now_compare_bph', [0.1, null, 10, 9, 8])), { value: 0.1, delta: 'thấp hơn BQ tháng 99%', tone: 'bad' });
  });
  test('thời gian xe thấp hơn là tốt; có định mức thì so định mức', () => {
    assert.equal(compareLead(r('opc_now_compare_gate', [30, null, 60, 60, 60])).tone, 'good');
    assert.equal(compareLead(r('opc_now_compare_gate', [30, null, 60, 60, 60], 20)).delta, 'cao hơn định mức 50%');
  });
  test('thiếu mốc so thì không có chênh lệch', () => {
    assert.equal(compareLead(r('opr_now_compare', [5, null, null, null, null])).delta, null);
  });
});

describe('Thẻ tàu: giờ và tỷ trọng', () => {
  test('clockText cùng ngày chỉ HH:mm, khác ngày có dd/MM', () => {
    assert.equal(clockText('2026-12-21T01:05:00Z', '2026-12-21T03:00:00Z', 'hôm nay'), '08:05 hôm nay');
    assert.equal(clockText('2026-12-19T01:05:00Z', '2026-12-21T03:00:00Z'), '19/12 08:05');
    assert.equal(clockText(null, null), '—');
  });
  test('dischargeShare trên tổng đã làm', () => {
    assert.equal(dischargeShare({ discharged: 30, loaded: 10 }), 75);
    assert.equal(dischargeShare({ discharged: 0, loaded: 0 }), null);
  });
});

describe('Thẻ tàu: tiến độ từng chiều', () => {
  test('legProgress: % đúng khi vượt, thanh tối đa 100, phần còn không âm; thiếu kế hoạch là null', () => {
    assert.deepEqual(legProgress(412, 520), { pct: (412 / 520) * 100, bar: (412 / 520) * 100, left: 108 });
    assert.deepEqual(legProgress(600, 500), { pct: 120, bar: 100, left: 0 });
    assert.equal(legProgress(10, null), null);
    assert.equal(legProgress(10, 0), null);
  });
});
