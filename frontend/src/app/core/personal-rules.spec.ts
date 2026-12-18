// Chạy bằng esbuild + node:test. Bộ lọc đã lưu và yêu thích, contract v1.15 mục 17 (17.5 #7).
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Problem } from './auth-rules';
import { resolvePeriod } from './period-rules';
import {
  FAVORITE_LIMIT, SavedFilterRequest, canLatest, favoriteTabs, filterNameError, filterProblem, filterQuery, filterRequest, filterSelection,
  filterSummary, moveFavorite, pickFavorites, sortFilters, tabOfReport, toggleFavorite, writableFavorites,
} from './personal-rules';

const RANGE = { dataStart: '2025-01-01', dataEnd: '2026-12-17' };
const problem = (p: Partial<Problem>): Problem => ({ status: 400, code: null, title: null, errors: {}, retryAfterSeconds: null, ...p });

test('kiểu cho "Luôn lấy kỳ mới nhất": mọi kiểu trừ tuỳ chọn', () => {
  for (const t of ['month', 'quarter', 'year', 'week', 'day', 'mtd', 'qtd', 'ytd'] as const) assert.equal(canLatest(t), true, t);
  assert.equal(canLatest('custom'), false);
});

test('filterRequest: latest thì mọi tham số kỳ null; cố định thì đúng tham số theo kiểu', () => {
  const latest = filterRequest('  Tháng này  ', { type: 'month', year: 2026, index: 12 }, 'yoy', true);
  assert.deepEqual(latest, { name: 'Tháng này', periodType: 'month', compare: 'yoy', latest: true, year: null, index: null, date: null, from: null, to: null });
  assert.deepEqual(filterRequest('a', { type: 'month', year: 2026, index: 11 }, 'prev', false),
    { name: 'a', periodType: 'month', compare: 'prev', latest: false, year: 2026, index: 11, date: null, from: null, to: null });
  // Năm: chỉ có year.
  assert.equal(filterRequest('a', { type: 'year', year: 2025, index: 1 }, 'yoy', false).index, null);
  assert.equal(filterRequest('a', { type: 'mtd', date: '2026-12-10' }, 'yoy', false).date, '2026-12-10');
  // Tuỳ chọn không có latest dù ô đang bật.
  const custom = filterRequest('a', { type: 'custom', from: '2026-11-01', to: '2026-11-30' }, 'yoy', true);
  assert.equal(custom.latest, false);
  assert.deepEqual([custom.from, custom.to], ['2026-11-01', '2026-11-30']);
  // Lũy kế năm không có "kỳ trước".
  assert.equal(filterRequest('a', { type: 'ytd', date: '2026-12-10' }, 'prev', true).compare, 'yoy');
});

test('filterQuery: latest → chỉ có period, không tham số kỳ; áp ra kỳ chứa dataEnd', () => {
  const q = filterQuery(filterRequest('a', { type: 'week', year: 2026, index: 40 }, 'prev', true));
  assert.deepEqual(q, { period: 'week', year: null, index: null, date: null, from: null, to: null, compare: 'prev' });
  const get = (k: string) => (q[k] == null ? null : String(q[k]));
  assert.deepEqual(resolvePeriod({ get }, RANGE), { type: 'week', year: 2026, index: 51 });
  const day = filterQuery(filterRequest('a', { type: 'day', date: '2026-01-01' }, 'yoy', true));
  assert.deepEqual(resolvePeriod({ get: k => (day[k] == null ? null : String(day[k])) }, RANGE), { type: 'day', date: '2026-12-17' });
});

test('filterQuery: kỳ cố định giữ đúng tham số; cùng kỳ thì bỏ khoá compare', () => {
  assert.deepEqual(filterQuery(filterRequest('a', { type: 'month', year: 2026, index: 11 }, 'yoy', false)),
    { period: 'month', year: 2026, index: 11, date: null, from: null, to: null, compare: null });
  assert.deepEqual(filterQuery(filterRequest('a', { type: 'custom', from: '2026-11-01', to: '2026-11-30' }, 'prev', false)),
    { period: 'custom', year: null, index: null, date: null, from: '2026-11-01', to: '2026-11-30', compare: 'prev' });
  assert.deepEqual(filterQuery(filterRequest('a', { type: 'year', year: 2025, index: 1 }, 'yoy', false)),
    { period: 'year', year: 2025, index: null, date: null, from: null, to: null, compare: null });
});

test('bộ lọc thiếu tham số (dữ liệu lạ) thì áp như kỳ mới nhất của kiểu đó', () => {
  const broken: SavedFilterRequest = { name: 'x', periodType: 'day', compare: 'yoy', latest: false, year: null, index: null, date: 'abc', from: null, to: null };
  assert.equal(filterSelection(broken), null);
  assert.equal(filterQuery(broken)['date'], null);
});

test('filterSummary', () => {
  assert.equal(filterSummary(filterRequest('a', { type: 'month', year: 2026, index: 12 }, 'yoy', true)), 'Tháng mới nhất · so cùng kỳ');
  assert.equal(filterSummary(filterRequest('a', { type: 'month', year: 2026, index: 11 }, 'prev', false)), 'Tháng 11/2026 · so kỳ trước');
  assert.equal(filterSummary(filterRequest('a', { type: 'custom', from: '2026-11-01', to: '2026-11-30' }, 'yoy', false)), '01–30/11/2026 · so cùng kỳ');
});

test('filterNameError: rỗng, 61 ký tự, trùng khác hoa thường (trừ chính nó khi đổi tên)', () => {
  const list = [{ id: 1, name: 'Tháng này' }];
  assert.equal(filterNameError('   ', list), 'Nhập tên bộ lọc.');
  assert.equal(filterNameError('x'.repeat(61), list), 'Tên tối đa 60 ký tự.');
  assert.equal(filterNameError('x'.repeat(60), list), null);
  assert.equal(filterNameError(' THÁNG NÀY ', list), 'Đã có bộ lọc trùng tên này.');
  assert.equal(filterNameError('tháng này', list, 1), null);
});

test('filterProblem: 409 và 400 ra câu tiếng Việt', () => {
  assert.deepEqual(filterProblem(problem({ status: 409, code: 'filter_name_taken' })), { field: 'name', text: 'Đã có bộ lọc trùng tên này.' });
  assert.equal(filterProblem(problem({ status: 409, code: 'filter_limit' })).text, 'Đã có 20 bộ lọc. Xoá bớt rồi lưu lại.');
  assert.deepEqual(filterProblem(problem({ errors: { name: ['Tên từ 1 đến 60 ký tự.'] } })), { field: 'name', text: 'Tên từ 1 đến 60 ký tự.' });
  assert.deepEqual(filterProblem(problem({ errors: { latest: ['Kỳ tuỳ chọn không lấy kỳ mới nhất.'] } })), { field: null, text: 'Kỳ tuỳ chọn không lấy kỳ mới nhất.' });
  assert.equal(filterProblem(problem({ status: 404 })).field, null);
  assert.equal(filterProblem(problem({ status: 0 })).text.startsWith('Không kết nối'), true);
});

test('sortFilters theo tên, không phân biệt hoa thường', () => {
  assert.deepEqual(sortFilters([{ name: 'quý' }, { name: 'Ngày' }, { name: 'đầu năm' }]).map(f => f.name), ['đầu năm', 'Ngày', 'quý']);
});

test('tabOfReport: ov_* về Tổng quan, còn lại theo màn gốc; *_summary và id lạ là null', () => {
  assert.equal(tabOfReport('ov_teu'), 'overview');
  assert.equal(tabOfReport('ov_roro_units'), 'overview');
  assert.equal(tabOfReport('tp_monthly'), 'throughput');
  assert.equal(tabOfReport('op_dwell'), 'operations');
  assert.equal(tabOfReport('rr_units'), 'roro');
  assert.equal(tabOfReport('fn_revenue'), 'finance');
  assert.equal(tabOfReport('wf_headcount'), 'workforce');
  for (const bad of ['tp_summary', 'TP_MONTHLY', ' tp_monthly', 'xx_a', 'tp', 'container.tp_monthly']) assert.equal(tabOfReport(bad), null, bad);
});

test('favoriteTabs: theo thứ tự xuất hiện, không trùng, chỉ tab được mở', () => {
  const ids = ['rr_units', 'tp_monthly', 'ov_teu', 'tp_mix', 'wf_headcount'];
  assert.deepEqual(favoriteTabs(ids, ['overview', 'throughput', 'roro', 'operations']), ['roro', 'throughput', 'overview']);
  assert.deepEqual(favoriteTabs(ids, ['overview']), ['overview']);
  assert.deepEqual(favoriteTabs([], ['overview']), []);
});

test('pickFavorites: đúng thứ tự yêu thích; báo cáo không có trong response thì bỏ', () => {
  const tp = { reports: [{ id: 'tp_mix' }, { id: 'tp_monthly' }] };
  const ov = { reports: [{ id: 'ov_teu' }] };
  const out = pickFavorites(['ov_teu', 'tp_monthly', 'rr_units', 'tp_lines', 'tp_mix'], { overview: ov, throughput: tp });
  assert.deepEqual(out.map(x => [x.id, x.tab]), [['ov_teu', 'overview'], ['tp_monthly', 'throughput'], ['tp_mix', 'throughput']]);
  assert.equal(out[1].dash, tp);
});

test('toggleFavorite: thêm vào cuối, bỏ ra; đủ 50 thì không thêm', () => {
  assert.deepEqual(toggleFavorite(['a_x'], 'tp_mix'), ['a_x', 'tp_mix']);
  assert.deepEqual(toggleFavorite(['a_x', 'tp_mix'], 'a_x'), ['tp_mix']);
  const full = Array.from({ length: FAVORITE_LIMIT }, (_, i) => `tp_${i}`);
  assert.equal(toggleFavorite(full, 'tp_new'), null);
  assert.equal(toggleFavorite(full, 'tp_3')?.length, FAVORITE_LIMIT - 1);
});

test('moveFavorite: đổi chỗ với thẻ đang hiện kế bên, id ẩn giữ chỗ', () => {
  const ids = ['a_1', 'hidden_1', 'b_1', 'c_1'];
  const visible = ['a_1', 'b_1', 'c_1'];
  assert.deepEqual(moveFavorite(ids, visible, 'b_1', -1), ['b_1', 'hidden_1', 'a_1', 'c_1']);
  assert.deepEqual(moveFavorite(ids, visible, 'b_1', 1), ['a_1', 'hidden_1', 'c_1', 'b_1']);
  assert.equal(moveFavorite(ids, visible, 'a_1', -1), null);
  assert.equal(moveFavorite(ids, visible, 'c_1', 1), null);
  assert.equal(moveFavorite(ids, visible, 'zz_1', 1), null);
});

test('C1: chưa đồng bộ với máy chủ (đang tải, tải lại, lỗi) thì không có danh sách gốc để ghi', () => {
  // Bấm sao lúc GET chưa về: trước đây ghi từ [] và xoá sạch danh sách trên máy chủ.
  assert.equal(writableFavorites({ loaded: false, loading: true, ids: [] }), null);
  assert.equal(writableFavorites({ loaded: false, loading: false, ids: [] }), null); // GET lỗi
  assert.equal(writableFavorites({ loaded: true, loading: true, ids: ['tp_mix'] }), null); // đang tải lại
  assert.deepEqual(writableFavorites({ loaded: true, loading: false, ids: ['tp_mix'] }), ['tp_mix']);
});

test('I2: xsrf_invalid ở 400 vẫn ra câu về phiên làm việc', () => {
  assert.equal(filterProblem(problem({ status: 400, code: 'xsrf_invalid' })).text, 'Phiên làm việc vừa thay đổi. Tải lại trang rồi làm lại.');
});

test('I7: trùng tên so như máy chủ (NFC, chữ hoa)', () => {
  // "Tháng" dựng sẵn (NFC) và tổ hợp (NFD) là cùng một tên.
  assert.equal(filterNameError('Tha\u0301ng nay', [{ id: 1, name: 'Tháng nay' }]), 'Đã có bộ lọc trùng tên này.');
});
