import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import type { Problem } from '../../core/auth-rules';
import {
  INTERVAL_HOURS, LOOKBACK_DAYS, SyncSchedule, isIntervalHours, lookbackLabel, nextRunText, requesterLabel, scheduleChanged, scheduleFailure, scheduleSummary, vnTimeDay,
} from './sync-schedule-rules';

const problem = (p: Partial<Problem>): Problem => ({ status: 400, code: null, title: null, errors: {}, retryAfterSeconds: null, ...p });
const schedule = (over: Partial<SyncSchedule>): SyncSchedule => ({
  enabled: true, intervalHours: 2, lookbackDays: null, nextRunAt: '2026-12-17T03:00:00Z', lastRunAt: '2026-12-17T01:00:01Z',
  updatedBy: 'admin', updatedAt: '2026-12-17T00:59:00Z', ...over,
});

describe('isIntervalHours (contract 12.5)', () => {
  test('đúng 8 giá trị 1, 2, 3, 4, 6, 8, 12, 24', () => {
    assert.deepEqual([...INTERVAL_HOURS], [1, 2, 3, 4, 6, 8, 12, 24]);
    for (const h of INTERVAL_HOURS) assert.ok(isIntervalHours(h));
  });
  test('giá trị khác bị từ chối, kể cả chuỗi số', () => {
    for (const h of [0, 5, 7, 48, 2.5, -1, '2', null, undefined]) assert.equal(isIntervalHours(h), false);
  });
});

describe('requesterLabel', () => {
  test('"auto" hiện "Tự động"; người dùng giữ nguyên', () => {
    assert.equal(requesterLabel('auto'), 'Tự động');
    assert.equal(requesterLabel('admin'), 'admin');
    assert.equal(requesterLabel('Auto'), 'Auto');
  });
});

describe('vnTimeDay: giờ Việt Nam, HH:mm dd/MM', () => {
  test('UTC cộng 7 giờ', () => {
    assert.equal(vnTimeDay('2026-12-17T03:00:00Z'), '10:00 17/12');
  });
  test('qua nửa đêm thì sang ngày sau', () => {
    assert.equal(vnTimeDay('2026-12-31T17:30:00Z'), '00:30 01/01');
  });
  test('chuỗi lạ trả nguyên văn', () => {
    assert.equal(vnTimeDay('không phải ngày'), 'không phải ngày');
  });
});

describe('nextRunText', () => {
  test('bật: "Lần tới" theo giờ Việt Nam', () => {
    assert.equal(nextRunText(schedule({})), 'Lần tới: 10:00 17/12');
  });
  test('bật mà chưa có mốc: sắp chạy', () => {
    assert.match(nextRunText(schedule({ nextRunAt: null })), /vài phút/);
  });
  test('chưa cài lần nào và đang tắt là hai câu khác nhau', () => {
    assert.match(nextRunText(schedule({ enabled: false, nextRunAt: null, updatedAt: null, updatedBy: null })), /^Chưa cài lịch/);
    assert.match(nextRunText(schedule({ enabled: false, nextRunAt: null })), /^Đang tắt/);
  });
});

describe('scheduleSummary', () => {
  test('bật mỗi N giờ kèm lần tới; tắt là "Tắt"', () => {
    assert.equal(scheduleSummary(schedule({ intervalHours: 6 })), 'Bật, mỗi 6 giờ, lấy lại từ đầu tháng trước · Lần tới 10:00 17/12');
    assert.equal(scheduleSummary(schedule({ intervalHours: 1, lookbackDays: 7 })), 'Bật, mỗi 1 giờ, lấy lại 7 ngày gần nhất · Lần tới 10:00 17/12');
    assert.equal(scheduleSummary(schedule({ enabled: false, nextRunAt: null })), 'Tắt');
  });
});

describe('scheduleChanged', () => {
  test('so cả công tắc, số giờ và số ngày lấy lại', () => {
    const saved = { enabled: false, intervalHours: 2, lookbackDays: null };
    assert.equal(scheduleChanged({ enabled: false, intervalHours: 2, lookbackDays: null }, saved), false);
    assert.equal(scheduleChanged({ enabled: true, intervalHours: 2, lookbackDays: null }, saved), true);
    assert.equal(scheduleChanged({ enabled: false, intervalHours: 4, lookbackDays: null }, saved), true);
    assert.equal(scheduleChanged({ enabled: false, intervalHours: 2, lookbackDays: 7 }, saved), true);
    assert.equal(scheduleChanged({ enabled: false, intervalHours: 2, lookbackDays: 7 }, { ...saved, lookbackDays: 7 }), false);
  });
});

describe('lookbackDays (contract v1.13)', () => {
  test('đúng 8 giá trị; null là từ đầu tháng trước', () => {
    assert.deepEqual([...LOOKBACK_DAYS], [1, 3, 7, 15, 30, 45, 60, 90]);
    assert.equal(lookbackLabel(null), 'Từ đầu tháng trước');
    assert.equal(lookbackLabel(7), '7 ngày gần nhất');
  });
});

describe('scheduleFailure', () => {
  test('400 gộp lỗi theo ô intervalHours và enabled', () => {
    const msg = scheduleFailure(problem({ code: 'validation', errors: { intervalHours: ['Số giờ không hợp lệ.'], enabled: ['Thiếu enabled.'] } }));
    assert.equal(msg, 'Số giờ không hợp lệ. Thiếu enabled.');
  });
  test('400 lỗi ô lookbackDays cũng hiện', () => {
    assert.equal(scheduleFailure(problem({ code: 'validation', errors: { lookbackDays: ['Số ngày sai.'] } })), 'Số ngày sai.');
  });
  test('400 không có lỗi theo ô thì dùng title', () => {
    assert.equal(scheduleFailure(problem({ code: 'validation', title: 'Dữ liệu sai.' })), 'Dữ liệu sai.');
  });
  test('403 nói rõ thiếu quyền', () => {
    assert.match(scheduleFailure(problem({ status: 403, code: 'forbidden' })), /không có quyền/);
  });
  test('mất mạng, 5xx: câu chung có gợi ý thử lại', () => {
    assert.match(scheduleFailure(problem({ status: 0 })), /Không kết nối được máy chủ/);
    assert.match(scheduleFailure(problem({ status: 503 })), /sự cố/);
  });
});
