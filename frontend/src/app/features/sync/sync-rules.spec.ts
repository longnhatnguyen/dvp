import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import type { Problem } from '../../core/auth-rules';
import {
  SyncRun, defaultSyncFrom, periodChoices, periodFailure, runDuration, syncFailure, validatePeriod, validateReason, validateSyncRange,
  parseVesselOrder, toggleVesselOrder, vesselNumber,
} from './sync-rules';

const problem = (p: Partial<Problem>): Problem => ({ status: 400, code: null, title: null, errors: {}, retryAfterSeconds: null, ...p });

const run = (over: Partial<SyncRun>): SyncRun => ({
  id: 1, startedAt: '2026-12-17T08:00:01Z', finishedAt: '2026-12-17T08:00:04Z', from: '2025-01-01', to: '2026-12-17',
  status: 'succeeded', requestedBy: 'admin', containerRows: 1, roroRows: 1, vesselRows: 1, error: null, ...over,
});

describe('validateSyncRange (contract 12.1)', () => {
  const today = '2026-12-17';
  test('để trống cả hai là hợp lệ: server tự chọn', () => {
    assert.deepEqual(validateSyncRange('', '', today), {});
  });
  test('ngày kết thúc sau hôm nay báo ở ô "Đến ngày"', () => {
    assert.ok(validateSyncRange('', '2026-12-18', today).to);
    assert.equal(validateSyncRange('', '2026-12-18', today).from, undefined);
  });
  test('trước 01/12/2024 báo ở ô "Từ ngày"; chỉ nhập "Đến ngày" thì báo ở ô đó', () => {
    assert.equal(validateSyncRange('2024-11-30', '', today).from, 'Dữ liệu chỉ đồng bộ từ 01/12/2024.');
    assert.deepEqual(validateSyncRange('', '2024-11-15', today), { to: 'Dữ liệu chỉ đồng bộ từ 01/12/2024.' });
    assert.deepEqual(validateSyncRange('2024-12-01', '2024-12-31', today), {});
  });
  test('từ ngày sau đến ngày; đến ngày trống thì so với hôm nay', () => {
    assert.ok(validateSyncRange('2026-12-10', '2026-12-01', today).from);
    assert.ok(validateSyncRange('2026-12-20', '', today).from);
    assert.deepEqual(validateSyncRange('2026-12-17', '', today), {});
  });
  test('khoảng dài hơn 1.096 ngày báo ở ô "Đến ngày"; đúng 1.096 ngày thì được', () => {
    // Từ mốc 01/12/2024 thì chỉ chạm được giới hạn từ 12/2027: giả lập "hôm nay" ở năm 2028.
    const later = '2028-01-01';
    assert.ok(validateSyncRange('2024-12-01', '2027-12-02', later).to);
    assert.deepEqual(validateSyncRange('2024-12-01', '2027-12-01', later), {});
  });
  test('ngày không có thật bị từ chối', () => {
    assert.ok(validateSyncRange('2026-02-30', '', today).from);
  });
});

describe('defaultSyncFrom: gợi ý giống luật server', () => {
  test('chưa có lần thành công: 01/12/2024 (contract v1.6)', () => {
    assert.equal(defaultSyncFrom([], '2026-12-17'), '2024-12-01');
    assert.equal(defaultSyncFrom([run({ status: 'failed', to: '2026-12-17' })], '2026-12-17'), '2024-12-01');
  });
  test('có rồi: đầu tháng trước tháng chứa `to` lớn nhất đã thành công, kể cả qua năm', () => {
    assert.equal(defaultSyncFrom([run({ to: '2026-11-30' }), run({ to: '2026-12-17' }), run({ status: 'failed', to: '2027-01-02' })], '2027-01-31'), '2026-11-01');
    assert.equal(defaultSyncFrom([run({ to: '2027-01-05' })], '2027-01-31'), '2026-12-01');
  });
  test('v1.13: lùi N ngày từ hôm nay, nhưng không sau ngày cuối đã thành công', () => {
    const today = '2026-12-18';
    assert.equal(defaultSyncFrom([run({ to: '2026-12-18' })], today, 7, today), '2026-12-11');
    assert.equal(defaultSyncFrom([run({ to: '2026-12-18' })], today, 1, today), '2026-12-17');
    assert.equal(defaultSyncFrom([run({ to: '2026-12-08' })], today, 3, today), '2026-12-08');
    assert.equal(defaultSyncFrom([run({ to: '2026-12-18' })], '2027-01-03', 7, '2027-01-03'), '2026-12-18'); // qua năm, hở 16 ngày
    assert.equal(defaultSyncFrom([], today, 7, today), '2024-12-01');
    // chọn `to` cũ hơn khoảng lùi: đầu tháng của `to` như v1.5
    assert.equal(defaultSyncFrom([run({ to: '2026-12-18' })], '2026-03-20', 7, today), '2026-03-01');
  });
  test('v1.5: chỉ chọn `to` cũ hơn lần gần nhất thì lấy đầu tháng của `to`', () => {
    assert.equal(defaultSyncFrom([run({ to: '2026-12-17' })], '2026-03-20'), '2026-03-01');
  });
});

describe('syncFailure: 409, 502, lỗi theo ô', () => {
  test('409 sync_running: báo đang có lần khác chạy, không gắn vào ô nào', () => {
    const f = syncFailure(problem({ status: 409, code: 'sync_running', title: 'Đang có một lần đồng bộ TOS chạy.' }));
    assert.equal(f.kind, 'running');
    assert.deepEqual(f.fields, {});
    assert.match(f.title ?? '', /đang có một lần đồng bộ khác/i);
  });
  test('502 sync_failed: dùng title của server và chỉ tới lịch sử', () => {
    const f = syncFailure(problem({ status: 502, code: 'sync_failed', title: 'Đồng bộ TOS không thành công. Số liệu cũ vẫn giữ nguyên.' }));
    assert.equal(f.kind, 'failed');
    assert.equal(f.title, 'Đồng bộ TOS không thành công. Số liệu cũ vẫn giữ nguyên.');
    assert.match(f.hint ?? '', /lịch sử/);
  });
  test('502 mà title đã chỉ tới lịch sử: không lặp câu', () => {
    const f = syncFailure(problem({ status: 502, code: 'sync_failed', title: 'Không thành công. Xem chi tiết lỗi trong lịch sử đồng bộ.' }));
    assert.equal(f.hint, null);
  });
  test('502 không phải sync_failed (proxy lỗi) không bị coi là lần đồng bộ lỗi', () => {
    assert.equal(syncFailure(problem({ status: 502 })).kind, 'other');
  });
  test('400 validation: lỗi gắn đúng ô, không có câu chung', () => {
    const f = syncFailure(problem({ code: 'validation', title: 'x', errors: { to: ['Ngày kết thúc không được sau hôm nay.'] } }));
    assert.equal(f.kind, 'validation');
    assert.equal(f.fields.to, 'Ngày kết thúc không được sau hôm nay.');
    assert.equal(f.title, null);
  });
  test('400 không có errors theo ô: vẫn có câu chung', () => {
    assert.equal(syncFailure(problem({ code: 'validation', title: 'Yêu cầu không hợp lệ.' })).title, 'Yêu cầu không hợp lệ.');
  });
  test('400 xsrf_invalid: báo tải lại trang, không coi là lỗi ô ngày', () => {
    const f = syncFailure(problem({ code: 'xsrf_invalid' }));
    assert.equal(f.kind, 'other');
    assert.match(f.hint ?? '', /Tải lại trang/);
  });
  test('mất mạng: không nói chuyện ô ngày', () => {
    const f = syncFailure(problem({ status: 0 }));
    assert.equal(f.kind, 'other');
    assert.match(f.title ?? '', /kết nối/);
  });
});

describe('validateReason (5–500 ký tự sau trim)', () => {
  test('trống, quá ngắn sau trim, quá dài bị từ chối', () => {
    assert.ok(validateReason(''));
    assert.ok(validateReason('   abcd   '));
    assert.ok(validateReason('x'.repeat(501)));
  });
  test('đủ 5 và đúng 500 ký tự được nhận', () => {
    assert.equal(validateReason('  abcde  '), null);
    assert.equal(validateReason('x'.repeat(500)), null);
  });
});

describe('kỳ ghi nhận: server quyết định khoảng hợp lệ', () => {
  const visit = { defaultPeriod: '2026-01', period: '2026-01', ata: null, berthDate: null, atd: null, lastWorkAt: null };
  test('gợi ý ±3 tháng quanh kỳ mặc định, qua được năm', () => {
    assert.deepEqual(periodChoices(visit), ['2025-10', '2025-11', '2025-12', '2026-01', '2026-02', '2026-03', '2026-04']);
  });
  test('gợi ý thêm các tháng tàu có tác nghiệp (theo giờ Việt Nam) và kỳ đang dùng', () => {
    // 2025-08-31T18:00Z là 01/09/2025 giờ VN.
    const v = { ...visit, period: '2025-06', ata: '2025-08-31T18:00:00Z', lastWorkAt: '2025-09-02T00:00:00Z' };
    const choices = periodChoices(v);
    assert.ok(choices.includes('2025-06'));
    assert.ok(choices.includes('2025-09'));
    assert.ok(!choices.includes('2025-08'));
    assert.deepEqual(choices, [...choices].sort());
  });
  test('FE chỉ kiểm dạng yyyy-MM, không tự chặn theo số tháng', () => {
    assert.equal(validatePeriod('2027-12'), null);
    assert.ok(validatePeriod(''));
    assert.ok(validatePeriod('2026-13'));
  });
  test('lỗi server gắn vào ô period/reason; 404 báo chuyến không còn', () => {
    const f = periodFailure(problem({ code: 'validation', errors: { period: ['Kỳ ghi nhận phải nằm trong khoảng tác nghiệp.'] } }));
    assert.equal(f.fields.period, 'Kỳ ghi nhận phải nằm trong khoảng tác nghiệp.');
    assert.equal(f.title, null);
    assert.equal(periodFailure(problem({ code: 'validation', errors: { reason: ['Lý do bắt buộc'] } })).fields.reason, 'Lý do bắt buộc');
    assert.equal(periodFailure(problem({ status: 404, code: 'not_found' })).gone, true);
  });
});

test('runDuration', () => {
  assert.equal(runDuration({ startedAt: '2026-12-17T08:00:01Z', finishedAt: '2026-12-17T08:00:04Z' }), '3 giây');
  assert.equal(runDuration({ startedAt: '2026-12-17T08:00:00Z', finishedAt: '2026-12-17T08:02:05Z' }), '2 phút 05 giây');
  assert.equal(runDuration({ startedAt: '2026-12-17T08:00:00Z', finishedAt: null }), null);
});

describe('sắp xếp chuyến tàu (contract 12.1, 14)', () => {
  test('mặc định atd tăng dần; giá trị lạ trên URL về mặc định', () => {
    assert.deepEqual(parseVesselOrder(null, null), { sort: 'atd', dir: 'asc' });
    assert.deepEqual(parseVesselOrder('teu', 'up'), { sort: 'atd', dir: 'asc' });
    assert.deepEqual(parseVesselOrder('operator', 'desc'), { sort: 'operator', dir: 'desc' });
  });

  test('bấm cột đang sắp thì đảo chiều, cột khác thì tăng dần', () => {
    assert.deepEqual(toggleVesselOrder({ sort: 'atd', dir: 'asc' }, 'atd'), { sort: 'atd', dir: 'desc' });
    assert.deepEqual(toggleVesselOrder({ sort: 'atd', dir: 'desc' }, 'atd'), { sort: 'atd', dir: 'asc' });
    assert.deepEqual(toggleVesselOrder({ sort: 'atd', dir: 'desc' }, 'shipKey'), { sort: 'shipKey', dir: 'asc' });
  });
});

describe('số của chuyến (contract v1.9 mục 12.3): TEU/cont và RoRo null độc lập', () => {
  test('null là "—", không phải 0; 0 thật vẫn là 0', () => {
    assert.equal(vesselNumber(null), '—');
    assert.equal(vesselNumber(undefined), '—');
    assert.equal(vesselNumber(0), '0');
  });
  test('chỉ xem được Sản lượng: TEU có số, RoRo là "—"; chỉ RoRo thì ngược lại', () => {
    const tp = { teu: 1250, boxes: 800, roroUnits: null, roroTonnes: null };
    assert.deepEqual([vesselNumber(tp.teu), vesselNumber(tp.boxes), vesselNumber(tp.roroUnits), vesselNumber(tp.roroTonnes, 1)], ['1.250', '800', '—', '—']);
    const rr = { teu: null, boxes: null, roroUnits: 42, roroTonnes: 61.25 };
    assert.deepEqual([vesselNumber(rr.teu), vesselNumber(rr.boxes), vesselNumber(rr.roroUnits), vesselNumber(rr.roroTonnes, 1)], ['—', '—', '42', '61,3']);
  });
});
