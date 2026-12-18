// Luật thuần của lịch đồng bộ tự động (contract v1.11 mục 12.5). Không phụ thuộc Angular.
import { type Problem, requestError } from '../../core/auth-rules';

/** SyncScheduleDto. Giờ là UTC; `nextRunAt` null khi tắt; `updatedBy`, `updatedAt` null khi chưa cài lần nào. */
export interface SyncSchedule {
  enabled: boolean;
  intervalHours: number;
  /** v1.13: số ngày lấy lại khi đồng bộ không chọn "Từ ngày"; null là từ đầu tháng trước. */
  lookbackDays: number | null;
  nextRunAt: string | null;
  lastRunAt: string | null;
  updatedBy: string | null;
  updatedAt: string | null;
}

/** Thân `PUT /api/sync/schedule`. */
export interface SyncScheduleInput {
  enabled: boolean;
  intervalHours: number;
  lookbackDays: number | null;
}

/** Contract 12.5: giá trị khác trong danh sách này server trả 400. */
export const INTERVAL_HOURS: readonly number[] = [1, 2, 3, 4, 6, 8, 12, 24];
/** Chưa cài lần nào: tắt, 2 giờ. */
export const DEFAULT_INTERVAL_HOURS = 2;

/** Contract v1.13 mục 12.5: số ngày lấy lại được chọn; null (không có trong danh sách) là "từ đầu tháng trước". */
export const LOOKBACK_DAYS: readonly number[] = [1, 3, 7, 15, 30, 45, 60, 90];

/** Nhãn ô chọn "Lấy lại". */
export function lookbackLabel(days: number | null): string {
  return days === null ? 'Từ đầu tháng trước' : `${days} ngày gần nhất`;
}

export function isIntervalHours(n: unknown): n is number {
  return typeof n === 'number' && INTERVAL_HOURS.includes(n);
}

/** Người chạy trong lịch sử: lần chạy của lịch là `"auto"` (contract v1.11). */
export const AUTO_REQUESTER = 'auto';

export function requesterLabel(requestedBy: string): string {
  return requestedBy === AUTO_REQUESTER ? 'Tự động' : requestedBy;
}

const VN_SHORT = new Intl.DateTimeFormat('vi-VN', {
  timeZone: 'Asia/Ho_Chi_Minh', day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit', hour12: false,
});

/** "10:00 17/12" theo giờ Việt Nam. Chuỗi không đọc được thì trả lại nguyên văn. */
export function vnTimeDay(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  const p = Object.fromEntries(VN_SHORT.formatToParts(d).map(x => [x.type, x.value]));
  return `${p['hour']}:${p['minute']} ${p['day']}/${p['month']}`;
}

/** Một dòng dưới công tắc: khi nào chạy lần tới, hoặc vì sao không chạy. */
export function nextRunText(s: SyncSchedule): string {
  if (!s.enabled) return s.updatedAt ? 'Đang tắt: chỉ đồng bộ khi bấm tay.' : 'Chưa cài lịch: chỉ đồng bộ khi bấm tay.';
  // Bật mà chưa có mốc: máy chủ kiểm mỗi phút, nên sắp chạy.
  return s.nextRunAt ? `Lần tới: ${vnTimeDay(s.nextRunAt)}` : 'Lần tới: trong vài phút.';
}

/** Dòng trạng thái ở trang lịch sử đồng bộ. */
export function scheduleSummary(s: SyncSchedule): string {
  if (!s.enabled) return 'Tắt';
  const next = s.nextRunAt ? vnTimeDay(s.nextRunAt) : 'trong vài phút';
  return `Bật, mỗi ${s.intervalHours} giờ, lấy lại ${lookbackLabel(s.lookbackDays).toLowerCase()} · Lần tới ${next}`;
}

/** Có gì khác với lịch đang lưu để bật nút Lưu. */
export function scheduleChanged(draft: SyncScheduleInput, saved: SyncScheduleInput): boolean {
  return draft.enabled !== saved.enabled || draft.intervalHours !== saved.intervalHours || draft.lookbackDays !== saved.lookbackDays;
}

/** Lỗi khi lưu lịch, hiện dưới form. 400 gộp lỗi theo ô; 403 nói rõ thiếu quyền. */
export function scheduleFailure(p: Problem): string {
  if (p.status === 400 && p.code !== 'xsrf_invalid') {
    const msgs = [...(p.errors['intervalHours'] ?? []), ...(p.errors['lookbackDays'] ?? []), ...(p.errors['enabled'] ?? [])];
    return msgs.length ? msgs.join(' ') : (p.title ?? 'Lịch đồng bộ chưa hợp lệ.');
  }
  if (p.status === 403 && p.code !== 'must_change_password') return 'Tài khoản của bạn không có quyền đổi lịch đồng bộ.';
  const m = requestError(p, 'Chưa lưu được lịch đồng bộ.');
  return m.hint ? `${m.title} ${m.hint}` : m.title;
}
