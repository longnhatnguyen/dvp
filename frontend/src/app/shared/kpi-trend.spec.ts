import assert from 'node:assert/strict';
import { test } from 'node:test';
import { trendLevel, trendTone } from './kpi-trend';

test('màu theo chiều tốt của KPI; KPI trung tính chỉ báo tăng/giảm', () => {
  assert.equal(trendTone('HigherBetter', false), 'bad');
  assert.equal(trendTone('HigherBetter', true), 'good');
  assert.equal(trendTone('LowerBetter', true), 'bad');
  assert.equal(trendTone('LowerBetter', false), 'good');
  assert.equal(trendTone('Neutral', false), 'fall');
});

test('độ đậm tăng theo độ lớn chênh lệch', () => {
  assert.equal(trendLevel(101, 100, false), 1);
  assert.equal(trendLevel(95, 100, false), 2);
  assert.equal(trendLevel(85, 100, false), 3);
  assert.equal(trendLevel(23376, 37212, false), 4); // −37,2%
  assert.equal(trendLevel(31.5, 30, true), 1); // +1,5 điểm %
  assert.equal(trendLevel(5, 0, false), 1);
});
