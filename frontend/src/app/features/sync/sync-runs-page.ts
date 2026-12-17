import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Pager } from '../../shared/pager';
import { DEFAULT_PAGE_SIZE, parsePaging } from '../../shared/pager-rules';
import { vnDateTime } from '../../core/data-source';
import { Icon, IconName } from '../../shared/icon';
import { loadError } from '../admin/admin-api';
import { SyncService } from './sync-api';
import { STATUS_LABEL, SyncStatus, SyncStatusDto, displayDay, runDuration } from './sync-rules';
import { SyncSchedule, requesterLabel, scheduleSummary } from './sync-schedule-rules';
import { toProblem } from '../../core/auth-rules';

/** Contract 12.1: mặc định 20 dòng. */
const PAGE_SIZE = DEFAULT_PAGE_SIZE;

const STATUS_ICON: Record<SyncStatus, IconName> = { running: 'refresh', succeeded: 'good', failed: 'critical' };

/** Lịch sử đồng bộ TOS (contract v1.4 mục 12.1, `GET /api/sync/runs`). Mới nhất trước. */
@Component({
  selector: 'app-sync-runs-page',
  imports: [Icon, RouterLink, Pager],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-head">
      <h1>Đồng bộ dữ liệu</h1>
      @if (data(); as d) {
        <span class="page-head__period">{{ d.lastSuccessAt ? 'Lần thành công gần nhất: ' + time(d.lastSuccessAt) : 'Chưa có lần đồng bộ thành công' }}</span>
      }
      @if (runs.isLoading() && data()) { <span class="page-head__busy" role="status">Đang cập nhật…</span> }
    </div>
    <p class="auto" aria-live="polite">
      <span class="auto__label">Đồng bộ tự động:</span>
      @if (schedule.hasValue()) {
        <span>{{ scheduleText(schedule.value()) }}</span>
      } @else if (scheduleFailure(); as f) {
        <span class="auto__error"><app-icon name="critical" [size]="14" />{{ f.text }}</span>
        @if (f.retry) { <button type="button" class="btn btn--link auto__retry" (click)="schedule.reload()">Thử lại</button> }
      } @else {
        <span class="auto__muted">đang tải…</span>
      }
    </p>

    @if (!data() && failure(); as f) {
      <div class="card error-box" role="alert">
        <app-icon [name]="f.forbidden ? 'lock' : 'critical'" [size]="22" />
        <div><b>{{ f.forbidden ? 'Không có quyền xem lịch sử đồng bộ' : 'Không tải được lịch sử đồng bộ' }}</b><p>{{ f.message }}</p></div>
        @if (f.forbidden) {
          <a class="btn" routerLink="/">Về trang đầu</a>
        } @else if (f.retry) {
          <button type="button" class="btn" (click)="runs.reload()"><app-icon name="refresh" [size]="16" />Thử lại</button>
        }
      </div>
    } @else if (!data()) {
      <div class="card" aria-busy="true" aria-label="Đang tải lịch sử đồng bộ">
        @for (i of [1, 2, 3, 4, 5]; track i) { <div class="skel"></div> }
      </div>
    } @else if (data()!.total === 0) {
      <div class="card empty">
        <p><b>Chưa có lần đồng bộ nào.</b></p>
        <p>Bấm <b>Đồng bộ dữ liệu</b> ở thanh trên cùng. Lần đầu nên để trống "Từ ngày" để lấy số từ 01/12/2024.</p>
      </div>
    } @else {
      <section class="card" [attr.aria-busy]="runs.isLoading()" aria-labelledby="runs-title">
        <h2 id="runs-title" class="sr-only" tabindex="-1">Các lần đồng bộ</h2>
        @if (runs.error()) {
          <div class="alert" role="alert"><app-icon name="critical" [size]="18" /><p>Không tải lại được lịch sử. Danh sách dưới đây là kết quả trước đó.</p></div>
        }
        <div class="table-wrap">
          <table class="data-table runs">
            <thead>
              <tr>
                <th scope="col">Bắt đầu</th>
                <th scope="col">Người chạy</th>
                <th scope="col">Khoảng ngày</th>
                <th scope="col">Trạng thái</th>
                <th scope="col" class="num">Container<span class="th-unit">dòng</span></th>
                <th scope="col" class="num">RoRo<span class="th-unit">dòng</span></th>
                <th scope="col" class="num">Chuyến tàu</th>
                <th scope="col" class="num">Cổng<span class="th-unit">ngày</span></th>
                <th scope="col" class="num">Lưu bãi<span class="th-unit">ngày</span></th>
                <th scope="col" class="num">Doanh thu<span class="th-unit">ngày</span></th>
                <th scope="col" class="num">Chấm công<span class="th-unit">tháng</span></th>
                <th scope="col">Thời gian chạy</th>
              </tr>
            </thead>
            <tbody>
              @if (runs.isLoading()) {
                @for (i of skelRows(); track i) { <tr class="skel-row" aria-hidden="true"><td colspan="12"><span class="skel-line"></span></td></tr> }
              } @else {
              @for (r of data()!.items; track r.id) {
                <tr [class.has-error]="!!r.error">
                  <td class="nowrap">{{ time(r.startedAt) }}</td>
                  <td translate="no">{{ requester(r.requestedBy) }}</td>
                  <td class="nowrap">{{ day(r.from) }} – {{ day(r.to) }}</td>
                  <td><span class="st" [class]="'st st--' + r.status"><app-icon [name]="icon[r.status]" [size]="14" />{{ label[r.status] }}</span></td>
                  <td class="num">{{ n(r.containerRows) }}</td>
                  <td class="num">{{ n(r.roroRows) }}</td>
                  <td class="num">{{ n(r.vesselRows) }}</td>
                  <td class="num">{{ n(r.gateRows) }}</td>
                  <td class="num">{{ n(r.dwellRows) }}</td>
                  <td class="num">{{ n(r.revenueRows) }}</td>
                  <td class="num">{{ n(r.staffRows) }}</td>
                  <td class="nowrap muted">{{ duration(r) ?? '—' }}</td>
                </tr>
                @if (r.error) {
                  <tr class="err-row"><td colspan="12"><span class="err-label">Lỗi:</span> {{ r.error }}</td></tr>
                }
              }
              }
            </tbody>
          </table>
        </div>
        <app-pager label="Phân trang lịch sử đồng bộ" [total]="data()!.total" [page]="paging().page" [pageSize]="paging().pageSize"
          (pageChange)="goPage($event)" (pageSizeChange)="setPageSize($event)" />
      </section>
    }
  `,
  styleUrls: ['../admin/admin-shared.scss'],
  styles: `
    :host { display: block; }
    .auto { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px; margin: -6px 0 16px; min-height: 22px; font-size: 13px; color: var(--text-2); }
    .auto__label { font-weight: 600; color: var(--text-1); }
    .auto__muted { color: var(--text-3); }
    .auto__error { display: inline-flex; align-items: center; gap: 4px; color: var(--critical-text); }
    .auto__retry { min-height: 0; font-size: 13px; }
    .skel-row td { padding: 14px 12px; }
    .table-wrap { overflow-x: auto; }
    .runs th, .runs td { vertical-align: top; }
    .nowrap { white-space: nowrap; }
    .th-unit { display: block; font-weight: 400; color: var(--text-3); font-size: 11px; }
    .st { display: inline-flex; align-items: center; gap: 5px; white-space: nowrap; font-weight: 600; }
    .st--succeeded { color: var(--good-text); }
    .st--failed { color: var(--critical-text); }
    .st--running { color: var(--text-2); }
    .runs tr.has-error > td { border-bottom: 0; }
    .err-row td { padding-top: 0; white-space: normal; color: var(--text-2); font-size: 13px; overflow-wrap: anywhere; }
    .err-label { font-weight: 600; color: var(--critical-text); }
    .empty { display: grid; gap: 8px; padding: 32px 16px; text-align: center; color: var(--text-2); p { margin: 0; } }
    .skel { height: 40px; margin-top: 8px; border-radius: 8px; background: var(--surface-2); }
  `,
})
export class SyncRunsPage {
  private readonly sync = inject(SyncService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly params = toSignal(this.route.queryParamMap, { requireSync: true });
  /** Trang và số dòng trên URL (`?page=2&size=50`) để Back và chia sẻ link giữ đúng trang. */
  protected readonly paging = computed(() => parsePaging(this.params().get('page'), this.params().get('size'), PAGE_SIZE));
  protected readonly runs = httpResource<SyncStatusDto>(() => ({
    url: '/api/sync/runs', params: { page: this.paging().page, pageSize: this.paging().pageSize },
  }));

  protected readonly data = computed(() => (this.runs.hasValue() ? this.runs.value() : null));
  protected readonly failure = computed(() => (this.runs.error() ? loadError(this.runs.error()) : null));
  protected readonly skelRows = computed(() => Array.from({ length: Math.min(20, Math.max(5, this.data()?.items.length ?? 5)) }, (_, i) => i));

  /** Lịch tự động (contract v1.11 mục 12.5): một dòng trạng thái trên bảng. */
  protected readonly schedule = httpResource<SyncSchedule>(() => '/api/sync/schedule');
  protected readonly scheduleFailure = computed(() => {
    const err = this.schedule.error();
    if (!err) return null;
    return toProblem(err).status === 403 ? { text: 'không có quyền xem lịch.', retry: false } : { text: 'không tải được lịch.', retry: true };
  });
  protected readonly scheduleText = scheduleSummary;
  protected readonly requester = requesterLabel;

  protected readonly label = STATUS_LABEL;
  protected readonly icon = STATUS_ICON;
  protected readonly time = vnDateTime;
  protected readonly day = displayDay;
  protected readonly duration = runDuration;
  /** Bản ghi cũ (trước v1.6) không có số cổng, lưu bãi…: "—", không phải 0. */
  protected n(v: number | null | undefined): string {
    return v == null ? '—' : v.toLocaleString('vi-VN');
  }

  protected goPage(page: number): void {
    this.navigate({ page: page > 1 ? page : null });
    document.getElementById('runs-title')?.focus();
  }

  protected setPageSize(size: number): void {
    this.navigate({ size: size === PAGE_SIZE ? null : size, page: null });
  }

  private navigate(params: Record<string, number | null>): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: params, queryParamsHandling: 'merge' });
  }

  constructor() {
    // Có lần đồng bộ vừa xong (bấm từ thanh trên cùng khi đang ở trang này): tải lại lịch sử.
    const start = this.sync.changed();
    effect(() => {
      if (this.sync.changed() !== start) this.runs.reload();
    });
    // Lưu lịch hoặc vừa có lần chạy: "Lần tới" đổi.
    const saved = this.sync.scheduleSaved();
    effect(() => {
      if (this.sync.changed() !== start || this.sync.scheduleSaved() !== saved) this.schedule.reload();
    });
  }
}
