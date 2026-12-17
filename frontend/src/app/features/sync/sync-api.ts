import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { toProblem } from '../../core/auth-rules';
import { DashboardState } from '../../core/dashboard-state';
import { SyncFailure, SyncRun, VesselVisit, syncFailure } from './sync-rules';
import { SyncSchedule, SyncScheduleInput } from './sync-schedule-rules';

const BASE = '/api/sync';

export type SyncOutcome = { ok: true; run: SyncRun } | { ok: false; failure: SyncFailure };

/**
 * Đồng bộ TOS (contract v1.4 mục 12). Giữ trạng thái "đang chạy" ở cấp app: người dùng đóng form hay đổi màn
 * trong lúc chạy thì nút vẫn biết, và kết quả vẫn được báo khi mở lại form.
 */
@Injectable({ providedIn: 'root' })
export class SyncService {
  private readonly http = inject(HttpClient);
  private readonly dashboard = inject(DashboardState);

  private readonly runningState = signal(false);
  readonly running = this.runningState.asReadonly();
  private readonly lastOutcomeState = signal<SyncOutcome | null>(null);
  /** Kết quả lần bấm gần nhất trong phiên trang này. */
  readonly lastOutcome = this.lastOutcomeState.asReadonly();
  /** Tăng sau mỗi lần chạy xong (thành công hay lỗi), để trang lịch sử tải lại. */
  private readonly changedState = signal(0);
  readonly changed = this.changedState.asReadonly();

  async run(from: string, to: string): Promise<SyncOutcome> {
    // Nút đã khoá khi đang chạy; chặn thêm ở đây cho trường hợp bấm hai lần trong cùng một khung hình.
    if (this.runningState()) return { ok: false, failure: { kind: 'running', fields: {}, title: 'Lần đồng bộ trước vẫn đang chạy.', hint: null } };
    this.runningState.set(true);
    this.lastOutcomeState.set(null);
    const body: { from?: string; to?: string } = {};
    if (from) body.from = from;
    if (to) body.to = to;
    let outcome: SyncOutcome;
    try {
      outcome = { ok: true, run: await firstValueFrom(this.http.post<SyncRun>(`${BASE}/tos`, body)) };
    } catch (err) {
      outcome = { ok: false, failure: syncFailure(toProblem(err)) };
    } finally {
      this.runningState.set(false);
    }
    this.lastOutcomeState.set(outcome);
    // Contract 12.1: gọi xong (200, 409 hay 502) thì tải lại màn đang xem và lịch sử. Lỗi validate không có gì mới.
    if (outcome.ok || outcome.failure.kind === 'running' || outcome.failure.kind === 'failed') {
      this.dashboard.reloadAll();
      this.changedState.update(n => n + 1);
    }
    return outcome;
  }

  /** Tăng sau mỗi lần lưu lịch tự động, để nơi khác đang hiện lịch tải lại. */
  private readonly scheduleSavedState = signal(0);
  readonly scheduleSaved = this.scheduleSavedState.asReadonly();

  /** Contract v1.11 mục 12.5. Trả lịch mới (đã tính lại `nextRunAt`). */
  async saveSchedule(input: SyncScheduleInput): Promise<SyncSchedule> {
    const saved = await firstValueFrom(this.http.put<SyncSchedule>(`${BASE}/schedule`, input));
    this.scheduleSavedState.update(n => n + 1);
    return saved;
  }

  clearOutcome(): void {
    this.lastOutcomeState.set(null);
  }

  updatePeriod(shipKey: string, period: string | null, reason: string): Promise<VesselVisit> {
    return firstValueFrom(
      this.http.put<VesselVisit>(`${BASE}/vessels/${encodeURIComponent(shipKey)}/period`, { period, reason: reason.trim() }),
    );
  }

  /** Đổi kỳ ghi nhận làm đổi số theo tháng: tải lại số của màn đang mở. */
  periodChanged(): void {
    this.dashboard.reloadAll();
  }
}
