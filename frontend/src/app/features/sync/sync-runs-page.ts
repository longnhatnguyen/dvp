import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { vnDateTime } from '../../core/data-source';
import { Icon, IconName } from '../../shared/icon';
import { loadError } from '../admin/admin-api';
import { SyncService } from './sync-api';
import { STATUS_LABEL, SyncStatus, SyncStatusDto, displayDay, runDuration } from './sync-rules';

const STATUS_ICON: Record<SyncStatus, IconName> = { running: 'refresh', succeeded: 'good', failed: 'critical' };

/** Lịch sử đồng bộ TOS (contract v1.4 mục 12.1, `GET /api/sync/runs`). Mới nhất trước. */
@Component({
  selector: 'app-sync-runs-page',
  imports: [Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-head">
      <h1>Đồng bộ dữ liệu</h1>
      @if (data(); as d) {
        <span class="page-head__period">{{ d.lastSuccessAt ? 'Lần thành công gần nhất: ' + time(d.lastSuccessAt) : 'Chưa có lần đồng bộ thành công' }}</span>
      }
      @if (runs.isLoading() && data()) { <span class="page-head__busy" role="status">Đang cập nhật…</span> }
    </div>
    <p class="lead">
      Số sản lượng container và RoRo lấy từ TOS, chỉ khi có người bấm <b>Đồng bộ dữ liệu</b> ở thanh trên cùng.
      Chạy lại cùng khoảng ngày không làm nhân đôi số; lỗi giữa chừng thì số cũ giữ nguyên.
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
    } @else if (data()!.items.length === 0) {
      <div class="card empty">
        <p><b>Chưa có lần đồng bộ nào.</b></p>
        <p>Bấm <b>Đồng bộ dữ liệu</b> ở thanh trên cùng. Lần đầu nên để trống "Từ ngày" để lấy số từ 01/01/2025.</p>
      </div>
    } @else {
      <section class="card" [class.stale]="runs.isLoading()" aria-labelledby="runs-title">
        <h2 id="runs-title" class="sr-only">Các lần đồng bộ</h2>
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
                <th scope="col">Thời gian chạy</th>
              </tr>
            </thead>
            <tbody>
              @for (r of data()!.items; track r.id) {
                <tr [class.has-error]="!!r.error">
                  <td class="nowrap">{{ time(r.startedAt) }}</td>
                  <td translate="no">{{ r.requestedBy }}</td>
                  <td class="nowrap">{{ day(r.from) }} – {{ day(r.to) }}</td>
                  <td><span class="st" [class]="'st st--' + r.status"><app-icon [name]="icon[r.status]" [size]="14" />{{ label[r.status] }}</span></td>
                  <td class="num">{{ n(r.containerRows) }}</td>
                  <td class="num">{{ n(r.roroRows) }}</td>
                  <td class="num">{{ n(r.vesselRows) }}</td>
                  <td class="nowrap muted">{{ duration(r) ?? '—' }}</td>
                </tr>
                @if (r.error) {
                  <tr class="err-row"><td colspan="8"><span class="err-label">Lỗi:</span> {{ r.error }}</td></tr>
                }
              }
            </tbody>
          </table>
        </div>
        @if (canShowMore()) {
          <div class="more"><button type="button" class="btn" (click)="limit.set(100)">Xem 100 lần gần nhất</button></div>
        }
      </section>
    }
  `,
  styleUrls: ['../admin/admin-shared.scss'],
  styles: `
    :host { display: block; }
    .lead { margin: -8px 0 16px; max-width: 72ch; font-size: 14px; color: var(--text-2); }
    .stale { opacity: 0.6; }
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
    .more { display: flex; justify-content: center; margin-top: 12px; }
    .empty { display: grid; gap: 8px; padding: 32px 16px; text-align: center; color: var(--text-2); p { margin: 0; } }
    .skel { height: 40px; margin-top: 8px; border-radius: 8px; background: var(--surface-2); }
  `,
})
export class SyncRunsPage {
  private readonly sync = inject(SyncService);
  protected readonly limit = signal(20);
  protected readonly runs = httpResource<SyncStatusDto>(() => ({ url: '/api/sync/runs', params: { limit: this.limit() } }));

  protected readonly data = computed(() => (this.runs.hasValue() ? this.runs.value() : null));
  protected readonly failure = computed(() => (this.runs.error() ? loadError(this.runs.error()) : null));
  protected readonly canShowMore = computed(() => this.limit() < 100 && (this.data()?.items.length ?? 0) >= this.limit());

  protected readonly label = STATUS_LABEL;
  protected readonly icon = STATUS_ICON;
  protected readonly time = vnDateTime;
  protected readonly day = displayDay;
  protected readonly duration = runDuration;
  protected n(v: number): string {
    return v.toLocaleString('vi-VN');
  }

  constructor() {
    // Có lần đồng bộ vừa xong (bấm từ thanh trên cùng khi đang ở trang này): tải lại lịch sử.
    const start = this.sync.changed();
    effect(() => {
      if (this.sync.changed() !== start) this.runs.reload();
    });
  }
}
