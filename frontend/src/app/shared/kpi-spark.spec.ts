import assert from 'node:assert/strict';
import { test } from 'node:test';
import { nearestIndex, sparkPath } from './kpi-spark';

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

test('rê chuột: chọn tháng có số gần nhất, bỏ qua tháng trống', () => {
  const d = [1, 2, null, null, 3, 4];
  assert.equal(nearestIndex(d, 0), 0);
  assert.equal(nearestIndex(d, 1), 5);
  assert.equal(nearestIndex(d, 0.45), 1); // vị trí 2,25 rơi vào tháng trống, gần tháng 1 hơn tháng 4
  assert.equal(nearestIndex(d, 0.6), 4);
  assert.equal(nearestIndex(d, 2), 5);
  assert.equal(nearestIndex([null, null], 0.5), null);
});
