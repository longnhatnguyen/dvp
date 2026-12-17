// Chạy bằng esbuild + node:test. Luật bộ chọn kỳ, contract v1.7 mục 15.
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  ALL_PERIOD_TYPES, basisOf, compareModesFor, cumulativeStart, effectiveCompare, isDay, isoWeekMonday, isoWeekOf, isoWeeksIn, optionHeadline, periodOptions, periodParams, periodUrl,
  PERIOD_LABEL, rangeLabel, resolvePeriod, selectionLabel,
} from './period-rules';

const RANGE = { dataStart: '2025-01-01', dataEnd: '2026-12-17' };
const q = (o: Record<string, string>) => ({ get: (k: string) => o[k] ?? null });

test('tuần ISO: biên năm và tuần 53', () => {
  assert.deepEqual(isoWeekOf('2026-12-17'), { year: 2026, week: 51 });
  assert.deepEqual(isoWeekOf('2026-11-30'), { year: 2026, week: 49 });
  // 01/01/2027 là thứ Sáu: thuộc tuần 53 của năm ISO 2026.
  assert.deepEqual(isoWeekOf('2027-01-01'), { year: 2026, week: 53 });
  // 29/12/2025 là thứ Hai: thuộc tuần 1 của năm ISO 2026.
  assert.deepEqual(isoWeekOf('2025-12-29'), { year: 2026, week: 1 });
  assert.equal(isoWeeksIn(2026), 53);
  assert.equal(isoWeeksIn(2025), 52);
  assert.equal(isoWeekMonday(2026, 49), '2026-11-30');
  assert.equal(isoWeekMonday(2026, 1), '2025-12-29');
});

test('danh sách tuần: tuần chứa dataEnd đầu tiên, ghi "đến dd/MM"; tuần đầu chạm dataStart', () => {
  const o = periodOptions('week', RANGE);
  assert.equal(o[0].label, 'Tuần 51/2026 (đến 17/12)');
  assert.equal(o[2].label, 'Tuần 49/2026 (30/11–06/12)');
  // 01/01/2025 là thứ Tư, thuộc tuần 1/2025 (30/12/2024–05/01/2025).
  assert.deepEqual([o[o.length - 1].year, o[o.length - 1].index], [2025, 1]);
});

test('danh sách tháng, quý: kỳ đang chạy ghi "(lũy kế)", không có kỳ trước dataStart', () => {
  const m = periodOptions('month', RANGE);
  assert.equal(m[0].label, 'Tháng 12/2026 (lũy kế)');
  assert.equal(m[1].label, 'Tháng 11/2026');
  assert.equal(m[m.length - 1].label, 'Tháng 1/2025');
  assert.equal(periodOptions('quarter', RANGE)[0].label, 'Quý 4/2026 (lũy kế)');
  assert.deepEqual(periodOptions('year', RANGE).map(x => x.label), ['Năm 2026 (lũy kế)', 'Năm 2025']);
});

test('đọc URL: mặc định theo dataEnd; kỳ lạ về kỳ mới nhất; ngày sai định dạng về mặc định', () => {
  assert.deepEqual(resolvePeriod(q({}), RANGE), { type: 'month', year: 2026, index: 12 });
  assert.deepEqual(resolvePeriod(q({ period: 'week' }), RANGE), { type: 'week', year: 2026, index: 51 });
  assert.deepEqual(resolvePeriod(q({ period: 'week', year: '2026', index: '49' }), RANGE), { type: 'week', year: 2026, index: 49 });
  assert.deepEqual(resolvePeriod(q({ period: 'month', year: '2030', index: '1' }), RANGE), { type: 'month', year: 2026, index: 12 });
  assert.deepEqual(resolvePeriod(q({ period: 'day', date: '2026-02-30' }), RANGE), { type: 'day', date: '2026-12-17' });
  assert.deepEqual(resolvePeriod(q({ period: 'ytd' }), RANGE), { type: 'ytd', date: '2026-12-17' });
  assert.deepEqual(resolvePeriod(q({ period: 'custom' }), RANGE), { type: 'custom', from: '2026-11-18', to: '2026-12-17' });
  // Ngoài khoảng nhưng đúng định dạng: vẫn gửi để API trả 400 theo trường.
  assert.deepEqual(resolvePeriod(q({ period: 'custom', from: '2025-01-01', to: '2026-11-20' }), RANGE),
    { type: 'custom', from: '2025-01-01', to: '2026-11-20' });
  // realtime, shift không bao giờ được gửi.
  assert.equal(resolvePeriod(q({ period: 'shift' }), RANGE).type, 'month');
});

test('tham số API theo kiểu kỳ, bỏ tham số không dùng', () => {
  assert.deepEqual(periodParams({ type: 'day', date: '2026-12-16' }, 'prev'), { periodType: 'day', compare: 'prev', date: '2026-12-16' });
  assert.deepEqual(periodParams({ type: 'week', year: 2026, index: 49 }, 'yoy'), { periodType: 'week', compare: 'yoy', year: 2026, index: 49 });
  assert.deepEqual(periodParams({ type: 'custom', from: '2026-10-15', to: '2026-11-20' }, 'prev'),
    { periodType: 'custom', compare: 'prev', from: '2026-10-15', to: '2026-11-20' });
  // Lũy kế không có kỳ trước: luôn gửi yoy.
  assert.deepEqual(periodParams({ type: 'ytd', date: '2026-12-17' }, 'prev'), { periodType: 'ytd', compare: 'yoy', date: '2026-12-17' });
});

test('URL của kỳ: xoá khoá của kiểu khác', () => {
  assert.deepEqual(periodUrl({ type: 'ytd', date: '2026-12-17' }),
    { period: 'ytd', date: '2026-12-17', year: null, index: null, from: null, to: null });
  assert.deepEqual(periodUrl({ type: 'year', year: 2025, index: 1 }),
    { period: 'year', year: 2025, index: null, date: null, from: null, to: null });
});

test('so sánh: ẩn "kỳ trước" khi lũy kế; giá trị lạ về cùng kỳ', () => {
  assert.deepEqual(compareModesFor('ytd'), ['yoy']);
  assert.deepEqual(compareModesFor('week'), ['prev', 'yoy']);
  assert.equal(effectiveCompare('month', 'prev'), 'prev');
  assert.equal(effectiveCompare('ytd', 'prev'), 'yoy');
  assert.equal(effectiveCompare('day', 'plan'), 'yoy');
  assert.equal(effectiveCompare('day', null), 'yoy');
});

test('cách gom số và nhãn khoảng', () => {
  assert.equal(basisOf('day'), 'workDate');
  assert.equal(basisOf('custom'), 'workDate');
  assert.equal(basisOf('ytd'), 'recording');
  assert.equal(rangeLabel('2026-12-01', '2026-12-07'), '01–07/12/2026');
  assert.equal(rangeLabel('2026-11-15', '2026-12-14'), '15/11–14/12/2026');
  assert.equal(rangeLabel('2025-12-15', '2026-01-14'), '15/12/2025–14/01/2026');
  assert.ok(isDay('2024-02-29') && !isDay('2025-02-29') && !isDay('17/12/2026'));
});

test('v1.8 lũy kế tháng, quý: thứ tự, nhãn, ngày đầu kỳ', () => {
  assert.deepEqual(ALL_PERIOD_TYPES, ['day', 'week', 'month', 'quarter', 'year', 'mtd', 'qtd', 'ytd', 'custom']);
  assert.deepEqual([PERIOD_LABEL.mtd, PERIOD_LABEL.qtd, PERIOD_LABEL.ytd], ['Lũy kế tháng', 'Lũy kế quý', 'Lũy kế năm']);
  assert.equal(cumulativeStart('mtd', '2026-12-17'), '2026-12-01');
  assert.equal(cumulativeStart('qtd', '2026-12-17'), '2026-10-01');
  assert.equal(cumulativeStart('qtd', '2026-10-01'), '2026-10-01');
  assert.equal(cumulativeStart('qtd', '2026-03-31'), '2026-01-01');
  assert.equal(cumulativeStart('qtd', '2026-08-05'), '2026-07-01');
  assert.equal(cumulativeStart('ytd', '2026-12-17'), '2026-01-01');
  // Cắt ở dataStart như API.
  assert.equal(cumulativeStart('qtd', '2025-02-10', { dataStart: '2025-01-15', dataEnd: '2026-12-17' }), '2025-01-15');
  assert.equal(selectionLabel({ type: 'mtd', date: '2026-12-17' }), 'lũy kế tháng 01–17/12/2026');
  assert.equal(selectionLabel({ type: 'qtd', date: '2026-12-17' }), 'lũy kế quý 01/10–17/12/2026');
  assert.equal(selectionLabel({ type: 'ytd', date: '2026-12-17' }), 'lũy kế năm 01/01–17/12/2026');
});

test('v1.8 lũy kế tháng, quý: đọc URL, tham số API, URL, so sánh', () => {
  assert.deepEqual(resolvePeriod(q({ period: 'mtd' }), RANGE), { type: 'mtd', date: '2026-12-17' });
  assert.deepEqual(resolvePeriod(q({ period: 'qtd', date: '2026-11-05' }), RANGE), { type: 'qtd', date: '2026-11-05' });
  assert.deepEqual(resolvePeriod(q({ period: 'mtd', date: '2026-13-01' }), RANGE), { type: 'mtd', date: '2026-12-17' });
  // Ngoài khoảng nhưng đúng định dạng: vẫn gửi để API trả 400 errors.date.
  assert.deepEqual(resolvePeriod(q({ period: 'qtd', date: '2024-06-30' }), RANGE), { type: 'qtd', date: '2024-06-30' });
  // Có "kỳ trước", khác lũy kế năm.
  assert.deepEqual(periodParams({ type: 'mtd', date: '2026-12-17' }, 'prev'), { periodType: 'mtd', compare: 'prev', date: '2026-12-17' });
  assert.deepEqual(periodParams({ type: 'qtd', date: '2026-12-17' }, 'yoy'), { periodType: 'qtd', compare: 'yoy', date: '2026-12-17' });
  assert.deepEqual(periodUrl({ type: 'qtd', date: '2026-12-17' }),
    { period: 'qtd', date: '2026-12-17', year: null, index: null, from: null, to: null });
  assert.deepEqual(compareModesFor('mtd'), ['prev', 'yoy']);
  assert.deepEqual(compareModesFor('qtd'), ['prev', 'yoy']);
  assert.equal(effectiveCompare('mtd', 'prev'), 'prev');
  assert.equal(effectiveCompare('qtd', 'prev'), 'prev');
  assert.equal(basisOf('mtd'), 'recording');
  assert.equal(basisOf('qtd'), 'recording');
});

test('nhãn kỳ trên bảng chọn điện thoại: nhãn chính + dòng phụ lũy kế/khoảng ngày', () => {
  const m = periodOptions('month', RANGE);
  assert.deepEqual(optionHeadline(m[0], RANGE.dataEnd), { main: 'Tháng 12/2026', sub: 'lũy kế đến 17/12' });
  assert.deepEqual(optionHeadline(m[1], RANGE.dataEnd), { main: 'Tháng 11/2026', sub: '' });
  const w = periodOptions('week', RANGE);
  assert.deepEqual(optionHeadline(w[0], RANGE.dataEnd), { main: 'Tuần 51/2026', sub: 'lũy kế đến 17/12' });
  assert.deepEqual(optionHeadline(w[1], RANGE.dataEnd), { main: 'Tuần 50/2026', sub: '07–13/12' });
  assert.deepEqual(optionHeadline(periodOptions('year', RANGE)[1], RANGE.dataEnd), { main: 'Năm 2025', sub: '' });
});
