// Chạy bằng esbuild + node:test (xem phase-03-frontend.md, mục "Test hàm thuần").
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { gap, kpiComparisons } from './format';
import { Alert, Dashboard, KpiValue, LiveDto } from './models';
import { alertDetail, liveSummary, opsPeriodSummary, periodSummary } from './period-summary';

function k(code: string, name: string, unit: string, value: number | null, previous: number | null, over: Partial<KpiValue> = {}): KpiValue {
  return {
    code, name, unit, format: 'number', decimals: 0, direction: 'HigherBetter', value, target: null, targetLabel: '', previous,
    status: 'none', sparkline: [], sparklineLabels: [], formula: '', tab: 'throughput', ...over,
  };
}

// Số thật của API v1.6, Tổng quan tháng 5/2026.
const KPIS: KpiValue[] = [
  k('teu', 'Sản lượng thông qua', 'TEU', 17258, 48713),
  k('vessel_calls', 'Lượt tàu', 'lượt', 21, 42),
  k('bph', 'Năng suất giải phóng tàu', 'moves/giờ', 40.2352, 47.1976, { decimals: 1, tab: 'operations' }),
];

const EMPTY_RATIO: Alert = {
  severity: 'critical', title: 'Tỷ lệ container rỗng', detail: '31,2% · ngưỡng 25,0% (+6,2 điểm %)', tab: 'throughput',
  kpiCode: 'empty_ratio', value: 31.2, reference: 25, referenceKind: 'threshold', unit: '%', format: 'percent', decimals: 1,
};
const BERTH: Alert = { ...EMPTY_RATIO, severity: 'warning', title: 'Chiếm dụng cầu bến', kpiCode: 'berth_occupancy', tab: 'operations', value: 74.6, reference: 70 };

function dash(kpis = KPIS, alerts: Alert[] = []): Dashboard {
  return {
    tab: 'overview',
    period: { type: 'month', year: 2026, index: 5, label: 'Tháng 5/2026', start: '2026-05-01', end: '2026-05-31', partial: false },
    compare: 'yoy', compareLabel: 'Cùng kỳ 2025', dataAsOf: '2026-12-17', simulated: false, kpis, reports: [], alerts,
  };
}

/** So chuỗi bỏ qua khoảng trắng không ngắt. */
const say = (d: Dashboard) => periodSummary(d).replace(/\u00a0/g, ' ');
const HEAD = 'Sản lượng tháng 5 đạt 17.258 TEU, thấp hơn cùng kỳ năm trước (48.713 TEU).';
const STAY = k('port_stay', 'Thời gian tàu ở cảng', 'giờ', 46.4, 18.8, { decimals: 1, direction: 'LowerBetter', tab: 'operations' });

test('một câu về sản lượng, thêm câu đáng lo khi xấu đi từ 10%', () => {
  assert.equal(say(dash()), `${HEAD} Đáng lo hơn là năng suất giải phóng tàu giảm còn 40,2 moves/giờ, trong khi cùng kỳ đạt 47,2 moves/giờ.`);
  assert.equal(say(dash([...KPIS, STAY])), `${HEAD} Đáng lo hơn là tàu nằm cảng lâu hơn: trung bình 46,4 giờ, trong khi cùng kỳ chỉ 18,8 giờ.`);
  const mild = { ...KPIS[2], value: 45 };
  assert.equal(say(dash([KPIS[0], mild])), HEAD);
});

test('đúng mốc 10% thì nhắc; không so được câu đầu thì không nối "Tuy nhiên"', () => {
  assert.ok(say(dash([KPIS[0], { ...KPIS[2], value: 45, previous: 50 }])).includes('giảm còn 45,0'));
  const s = say(dash([{ ...KPIS[0], previous: null }, STAY]));
  assert.ok(s.endsWith('để so sánh. Tàu nằm cảng lâu hơn: trung bình 46,4 giờ, trong khi cùng kỳ chỉ 18,8 giờ.'));
});

test('sản lượng tăng mà khai thác xấu đi thì mở bằng "Tuy nhiên"', () => {
  const up = { ...KPIS[0], value: 50000 };
  assert.ok(say(dash([up, STAY])).includes('cao hơn cùng kỳ năm trước (48.713 TEU). Tuy nhiên, tàu nằm cảng lâu hơn'));
});

test('vượt ngưỡng: gọi tên mục nghiêm trọng trước, đếm mục cần theo dõi', () => {
  assert.ok(say(dash(KPIS, [EMPTY_RATIO, BERTH])).endsWith(' 1 mục vượt ngưỡng nghiêm trọng: tỷ lệ container rỗng; 1 mục cần theo dõi.'));
  assert.ok(periodSummary(dash(KPIS, [BERTH])).endsWith(' 1 mục cần theo dõi: chiếm dụng cầu bến.'));
});

test('không cảnh báo: chỉ nói "không vượt ngưỡng" khi có KPI có ngưỡng', () => {
  assert.ok(!periodSummary(dash()).includes('ngưỡng'));
  const withThreshold = [...KPIS, k('empty_ratio', 'Tỷ lệ rỗng', '%', 18.2, 30.1, { format: 'percent', decimals: 1, target: 25, status: 'good' })];
  assert.ok(periodSummary(dash(withThreshold)).endsWith('Không có chỉ tiêu nào vượt ngưỡng.'));
});

test('chưa có số năm trước', () => {
  const kpis = KPIS.map(x => ({ ...x, previous: null }));
  assert.equal(say(dash(kpis)), 'Sản lượng tháng 5 đạt 17.258 TEU. Chưa có số cùng kỳ năm trước để so sánh.');
});

test('không có KPI sản lượng (chỉ quyền Khai thác): chỉ còn vế đáng lo và cảnh báo', () => {
  assert.equal(say(dash([STAY])), 'Tàu nằm cảng lâu hơn: trung bình 46,4 giờ, trong khi cùng kỳ chỉ 18,8 giờ.');
  assert.equal(say(dash([{ ...KPIS[2], value: 47 }], [BERTH])), '1 mục cần theo dõi: chiếm dụng cầu bến.');
});

test('quá 4 mục nghiêm trọng thì gộp phần còn lại', () => {
  const alerts = [1, 2, 3, 4, 5, 6].map(i => ({ ...EMPTY_RATIO, title: `Mục ${i}` }));
  assert.ok(periodSummary(dash(KPIS, alerts)).includes('mục 4 và 2 mục khác.'));
});

test('mốc bằng 0: nêu hai con số, không tính %', () => {
  assert.ok(say(dash([{ ...KPIS[0], previous: 0 }])).endsWith('cao hơn cùng kỳ năm trước (0 TEU).'));
});

test('cảnh báo ngưỡng định dạng như ô KPI', () => {
  assert.equal(alertDetail(EMPTY_RATIO), '31,2% · ngưỡng 25,0% · +6,2');
  // Làm tròn ra chênh 0 thì thêm chữ số thập phân; thiếu referenceKind thì ghi "so với".
  assert.equal(alertDetail({ ...EMPTY_RATIO, value: 25.04 }), '25,04% · ngưỡng 25,00% · +0,04');
  assert.equal(alertDetail({ ...EMPTY_RATIO, decimals: null, referenceKind: null }), '31,2% · so với 25,0% · +6,2');
  // Thiếu số: giữ nguyên chuỗi của server.
  assert.equal(alertDetail({ ...EMPTY_RATIO, value: null }), EMPTY_RATIO.detail);
  assert.equal(gap(31.2, 25, 'percent', 1).text, '+6,2');
});

test('so kỳ trước, kỳ quý, và số bằng nhau', () => {
  const d = { ...dash([KPIS[0]]), compare: 'prev' as const };
  assert.equal(say(d), 'Sản lượng tháng 5 đạt 17.258 TEU, thấp hơn kỳ trước (48.713 TEU).');
  const q = { ...d, period: { ...d.period, type: 'quarter' as const, index: 2 }, kpis: [{ ...KPIS[0], previous: KPIS[0].value }] };
  assert.equal(say(q), 'Sản lượng quý 2 đạt 17.258 TEU, bằng kỳ trước.');
});

test('Định kỳ: có kế hoạch thì nói mức hoàn thành, chưa nhập thì so cùng kỳ', () => {
  const plan = k('teu_plan', 'Kế hoạch', 'TEU', 18000, null);
  const pct = k('teu_plan_pct', 'Hoàn thành', '%', 95.9, null, { format: 'percent', decimals: 1 });
  const s = opsPeriodSummary(dash([KPIS[0], plan, pct])).replace(/\u00a0/g, ' ');
  assert.equal(s, 'Sản lượng tháng 5 đạt 17.258 TEU, bằng 95,9% kế hoạch (18.000 TEU).');
  assert.equal(opsPeriodSummary(dash([KPIS[0]])), periodSummary(dash([KPIS[0]])));
});

test('Hiện tại: đếm tàu chậm, ghi mức lấp đầy; không được xem thì bỏ phần đó', () => {
  const live = (over: object) => ({ tab: 'opc_now', vessels: [{ status: 'slow' }, { status: 'ok' }, { status: 'none' }], reports: [], ...over }) as unknown as LiveDto;
  assert.equal(liveSummary(live({})), 'Đang có 3 tàu làm hàng ở cầu, 1 tàu chậm định mức.');
  assert.equal(liveSummary(live({ vessels: [] })), 'Chưa có tàu nào đang làm hàng ở cầu.');
  assert.equal(liveSummary(live({ vessels: [{ status: 'ok' }, { status: 'none' }] })), 'Đang có 2 tàu làm hàng ở cầu.');
  const yard = [{ id: 'opc_now_occupancy', series: [{ data: [89.9] }] }];
  assert.equal(liveSummary(live({ vessels: null, reports: yard })), 'Bãi lấp đầy 89,9%.');
});
