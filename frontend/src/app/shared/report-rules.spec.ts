import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { Report } from '../core/models';
import { axisUnit, barLineSeries, collapseRanked, isRanked, missingIndices, missingLabel, rankWithOther, runs, topNOf } from './report-rules';

// Số thật tp_lines tháng 5/2026: 14 hãng.
const CATS = ['SIT', 'C89', 'NOS', 'HAS', 'SKR', 'SNL', 'SOC', 'SOC1', 'HMM', 'WHL', 'SOC2', 'COS', 'FES', 'AEL'];
const VALS = [10697, 2772, 2257, 493, 488, 229, 193, 36, 34, 26, 16, 6, 6, 5];

test('Top 5 + "Khác (9)", tổng và tỷ trọng tính trên tất cả các hãng', () => {
  const r = rankWithOther(CATS, VALS, 5);
  assert.deepEqual(r.rows.map(x => x.name), ['SIT', 'C89', 'NOS', 'HAS', 'SKR']);
  assert.equal(r.other?.name, 'Khác (9)');
  assert.equal(r.other?.value, 551);
  assert.equal(r.total, 17258);
  assert.equal(r.count, 14);
  assert.equal(Math.round(r.rows[0].share), 62);
  assert.equal(Math.round(r.other!.share), 3);
});

test('bản phóng to: đủ mọi hãng, không có dòng Khác', () => {
  const r = rankWithOther(CATS, VALS, Infinity);
  assert.equal(r.rows.length, 14);
  assert.equal(r.other, null);
});

test('xếp giảm dần dù API trả lộn xộn; mục null bị bỏ, không tính như 0', () => {
  const r = rankWithOther(['A', 'B', 'C'], [1, null, 5], 5);
  assert.deepEqual(r.rows.map(x => x.name), ['C', 'A']);
  assert.equal(r.count, 2);
});

test('chỉ dư đúng 1 mục ngoài top thì hiện luôn, không gộp "Khác (1)"', () => {
  const r = rankWithOther(['A', 'B', 'C', 'D', 'E', 'F'], [6, 5, 4, 3, 2, 1], 5);
  assert.equal(r.rows.length, 6);
  assert.equal(r.other, null);
});

const monthly = (data: (number | null)[], kind: Report['kind'] = 'bar-vs-line'): Report => ({
  id: 'x', title: '', subtitle: null, kind, unit: '', format: 'number', decimals: 0,
  categories: data.map((_, i) => `T${i + 1}`),
  series: [{ name: 'Thực hiện', role: kind === 'stacked-bar' ? 'part' : 'actual', data }, { name: 'Năm trước', role: 'compare', data: data.map(() => 1) }],
});

test('tháng không có số: null nằm trước tháng cuối có số; null ở cuối (tháng chưa tới) không tính', () => {
  const r = monthly([53, 55, 57, 51, 40, null, null, 46, 53, null, null, null]);
  assert.deepEqual(missingIndices(r), [5, 6]);
  assert.equal(missingLabel(r), 'T6–T7');
  assert.equal(missingLabel(monthly([1, 2, 3])), null);
  assert.equal(missingLabel(monthly([null, 2, null, 3])), 'T1, T3');
});

test('số 0 là số thật, không phải thiếu số liệu', () => {
  assert.deepEqual(missingIndices(monthly([5, 0, 0, 7])), []);
});

test('runs gộp chỉ số liền nhau', () => {
  assert.deepEqual(runs([0, 2, 3, 4, 7]), [[0, 0], [2, 4], [7, 7]]);
});

test('isRanked: thanh ngang không ngưỡng, nhiều hơn 5 mục', () => {
  const hbar = { ...monthly([1, 2, 3, 4, 5, 6]), kind: 'hbar' } as Report;
  assert.equal(isRanked(hbar), true);
  assert.equal(isRanked({ ...hbar, thresholds: [{ label: 'x', value: 1, severity: 'warning' }] }), false);
  assert.equal(isRanked({ ...hbar, categories: ['a'] }), false);
});

test('collapseRanked: bảng trong thẻ giữ Top 5 theo thứ tự hạng, mỗi series của "Khác" là tổng phần còn lại', () => {
  const r: Report = {
    id: 'tp_lines', title: '', subtitle: null, kind: 'hbar', unit: 'TEU', format: 'number', decimals: 0,
    categories: CATS,
    series: [
      { name: 'TEU', role: 'actual', data: VALS },
      { name: 'Lượt tàu', role: 'compare', data: CATS.map((_, i) => (i === 13 ? null : 1)) },
    ],
  };
  const c = collapseRanked(r, 5);
  assert.deepEqual(c.categories, ['SIT', 'C89', 'NOS', 'HAS', 'SKR', 'Khác (9)']);
  assert.deepEqual(c.series[0].data, [10697, 2772, 2257, 493, 488, 551]);
  assert.equal(c.series[1].data[5], 8); // 9 hãng còn lại, một hãng không có số lượt tàu
  assert.equal(collapseRanked({ ...r, categories: CATS.slice(0, 6), series: [{ ...r.series[0], data: VALS.slice(0, 6) }] }, 5).categories.length, 6);
});

test('trục theo ngày (v1.7): ô thiếu số ghi "ngày", ô null sau dataEnd không tính', () => {
  const r = {
    id: 'ov_teu', kind: 'bar-vs-line', categories: ['01/12', '02/12', '03/12', '04/12'],
    series: [
      { name: 'Thực hiện', role: 'actual', data: [5, null, 7, null] },
      { name: 'Năm 2025', role: 'compare', data: [1, 2, 3, 4] },
    ],
  } as unknown as Report;
  assert.equal(axisUnit(r), 'ngày');
  assert.deepEqual(missingIndices(r), [1]);
  assert.equal(missingLabel(r), '02/12');
  assert.equal(axisUnit({ categories: ['T1', 'T2'] }), 'tháng');
  assert.equal(axisUnit({ categories: ['T1/26', 'T2/26'] }), 'tháng');
});

test('cột-đường: chuỗi so sánh lấy theo role, không theo vị trí', () => {
  const r = {
    series: [
      { name: 'Kỳ trước 08/09–14/10/2026', role: 'compare', data: [1] },
      { name: 'Thực hiện', role: 'actual', data: [2] },
    ],
  } as unknown as Report;
  const s = barLineSeries(r);
  assert.equal(s.actual.name, 'Thực hiện');
  assert.equal(s.comparison?.name, 'Kỳ trước 08/09–14/10/2026');
});

test('topNOf: tồn bãi theo loại hàng hiện đủ mọi mã, thẻ xếp hạng khác vẫn Top 5', () => {
  const types = ['GP', 'MT', 'DG', 'RF', 'ER', 'OH', 'DR', 'OT', 'W2'];
  const values = [9351, 1616, 200, 120, 62, 42, 42, 1, 1];
  const all = rankWithOther(types, values, topNOf({ id: 'opc_now_stock_type' }));
  assert.deepEqual(all.rows.map(x => x.name), types);
  assert.equal(all.other, null);
  assert.equal(rankWithOther(types, values, topNOf({ id: 'opc_now_stock_line' })).other?.count, 4);
});
