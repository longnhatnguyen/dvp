import assert from 'node:assert/strict';
import { test } from 'node:test';
import { sparkPath } from './kpi-spark';

test('tháng không có số làm đứt nét, không nối qua và không vẽ như 0', () => {
  const p = sparkPath([1, 2, null, null, 3, 4], 50, 10, 0)!;
  assert.equal((p.line.match(/M/g) ?? []).length, 2);
  assert.ok(!p.line.includes('L20.0') && !p.line.includes('L30.0'), p.line);
  assert.ok(p.dot?.startsWith('M50.0,'));
});

test('kỳ đang xem không có số: không có chấm cuối', () => {
  assert.equal(sparkPath([1, 2, 3, null], 30, 10, 0)!.dot, null);
});

test('dưới 2 điểm có số thì không vẽ', () => {
  assert.equal(sparkPath([null, 5, null], 30, 10, 0), null);
  assert.equal(sparkPath([], 30, 10, 0), null);
});
