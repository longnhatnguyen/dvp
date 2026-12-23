import assert from 'node:assert/strict';
import { test } from 'node:test';
import { trendTone } from './kpi-trend';

test('màu theo chiều tốt của KPI; KPI trung tính chỉ báo tăng/giảm', () => {
  assert.equal(trendTone('HigherBetter', false), 'bad');
  assert.equal(trendTone('HigherBetter', true), 'good');
  assert.equal(trendTone('LowerBetter', true), 'bad');
  assert.equal(trendTone('LowerBetter', false), 'good');
  assert.equal(trendTone('Neutral', false), 'fall');
});
