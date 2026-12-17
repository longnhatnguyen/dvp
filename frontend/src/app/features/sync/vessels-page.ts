import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DashboardState } from '../../core/dashboard-state';
import { vnDateTime } from '../../core/data-source';
import { Icon } from '../../shared/icon';
import { loadError } from '../admin/admin-api';
import { PeriodForm } from './period-form';
import { SyncService } from './sync-api';
import { VesselVisit, addMonths, displayMonth, isMonth, vnMonth } from './sync-rules';

/**
 * Kỳ ghi nhận chuyến tàu (contract v1.4 mục 12.3): chuyến có kỳ ghi nhận hoặc kỳ mặc định là tháng đang xem.
 * Tháng nằm trên URL (`?thang=2026-11`) để chia sẻ link và để nút Back trả lại tháng trước.
 */
@Component({
  selector: 'app-vessels-page',
  imports: [Icon, RouterLink, PeriodForm],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrls: ['../admin/admin-shared.scss'],
  template: `
    <div class="page-head">
      <h1>Kỳ ghi nhận chuyến tàu</h1>
      @if (summary(); as s) { <span class="page-head__period">{{ s }}</span> }
      @if (vessels.isLoading() && list()) { <span class="page-head__busy" role="status">Đang cập nhật…</span> }
    </div>
    <p class="lead">
      Số theo tháng gom theo kỳ ghi nhận của chuyến. Mặc định là tháng tàu rời cầu. Chuyến giáp tháng có thể chuyển sang kỳ khác
      (tháng tàu làm hàng, hoặc tháng gần kỳ mặc định), kèm lý do. Đồng bộ TOS không ghi đè kỳ đã sửa tay.
    </p>

    <div class="card bar" role="group" aria-label="Chọn tháng">
      <button type="button" class="icon-btn" (click)="go(-1)" [attr.aria-label]="'Tháng trước: ' + label(prev())"><app-icon name="chevronLeft" /></button>
      <label class="month">
        <span class="sr-only">Tháng</span>
        <input class="input" type="month" name="thang" [value]="month()" [max]="current" (change)="setMonth($any($event.target).value)" />
      </label>
      <button type="button" class="icon-btn" (click)="go(1)" [disabled]="month() >= current" [attr.aria-label]="'Tháng sau: ' + label(next())"><app-icon name="chevron" /></button>
      <div role="status" class="done">
        @if (done(); as m) { <span><app-icon name="good" [size]="16" />{{ m }}</span> }
      </div>
    </div>

    @if (!list() && failure(); as f) {
      <div class="card error-box" role="alert">
        <app-icon [name]="f.forbidden ? 'lock' : 'critical'" [size]="22" />
        <div><b>{{ f.forbidden ? 'Không có quyền xem kỳ ghi nhận' : 'Không tải được danh sách chuyến tàu' }}</b><p>{{ f.message }}</p></div>
        @if (f.forbidden) {
          <a class="btn" routerLink="/">Về trang đầu</a>
        } @else if (f.retry) {
          <button type="button" class="btn" (click)="vessels.reload()"><app-icon name="refresh" [size]="16" />Thử lại</button>
        }
      </div>
    } @else if (!list()) {
      <div class="card" aria-busy="true" aria-label="Đang tải danh sách chuyến tàu">
        @for (i of [1, 2, 3, 4, 5, 6]; track i) { <div class="skel"></div> }
      </div>
    } @else if (list()!.length === 0) {
      <div class="card empty">
        <p><b>Không có chuyến tàu nào ghi nhận trong tháng {{ label(month()) }}.</b></p>
        @if (neverSynced()) {
          <p>Chưa đồng bộ TOS lần nào. Bấm <b>Đồng bộ dữ liệu</b> ở thanh trên cùng để lấy số chuyến tàu.</p>
        } @else {
          <p>Có thể tháng này chưa được đồng bộ, hoặc TOS không có tác nghiệp.</p>
        }
      </div>
    } @else {
      <section class="card" [class.stale]="vessels.isLoading()" aria-labelledby="vs-title">
        <h2 id="vs-title" class="sr-only">Danh sách chuyến tàu tháng {{ label(month()) }}</h2>
        @if (vessels.error()) {
          <div class="alert" role="alert"><app-icon name="critical" [size]="18" /><p>Không tải lại được danh sách. Bảng dưới đây là kết quả trước đó.</p></div>
        }
        <div class="table-wrap">
          <table class="data-table vs">
            <thead>
              <tr>
                <th scope="col">Chuyến</th>
                <th scope="col">Hãng</th>
                <th scope="col">Cầu</th>
                <th scope="col">Rời cầu</th>
                <th scope="col" class="num">TEU</th>
                <th scope="col" class="num">Cont</th>
                <th scope="col" class="num">Xe RoRo</th>
                @if (hasTonnes()) { <th scope="col" class="num">Tấn RoRo</th> }
                <th scope="col">Kỳ ghi nhận</th>
                <th scope="col"><span class="sr-only">Thao tác</span></th>
              </tr>
            </thead>
            <tbody>
              @for (v of list(); track v.shipKey) {
                <tr [class.moved]="v.period !== month()">
                  <th scope="row">
                    <span class="ship" translate="no">{{ shipName(v) }}</span>
                    <span class="key" translate="no">{{ v.shipKey }}</span>
                  </th>
                  <td translate="no">{{ v.operator ?? '—' }}</td>
                  <td translate="no">{{ v.berth ?? '—' }}</td>
                  <td class="nowrap">
                    @if (v.atd) { {{ time(v.atd) }} } @else if (v.lastWorkAt) { <span class="muted">Tác nghiệp cuối {{ time(v.lastWorkAt) }}</span> } @else { — }
                  </td>
                  <td class="num">{{ n(v.teu) }}</td>
                  <td class="num">{{ n(v.boxes) }}</td>
                  <td class="num">{{ n(v.roroUnits) }}</td>
                  @if (hasTonnes()) { <td class="num">{{ n(v.roroTonnes, 1) }}</td> }
                  <td>
                    <span class="period">{{ label(v.period) }}</span>
                    @if (v.isManual) {
                      <span class="tag" [title]="'Sửa tay bởi ' + v.manualBy + '. Lý do: ' + v.manualReason">Sửa tay</span>
                      <span class="sub">Mặc định {{ label(v.defaultPeriod) }}</span>
                    }
                    @if (v.period !== month()) { <span class="sub">Đã chuyển khỏi tháng {{ label(month()) }}</span> }
                    @if (v.isManual && v.manualReason) { <span class="sub reason">“{{ v.manualReason }}”</span> }
                  </td>
                  <td class="act">
                    <button type="button" class="btn" (click)="editing.set(v)" [attr.aria-label]="'Đổi kỳ ghi nhận chuyến ' + shipName(v)">
                      <app-icon name="adminPencil" [size]="15" />Đổi kỳ
                    </button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </section>
    }

    @if (editing(); as v) {
      <app-period-form [visit]="v" (closed)="editing.set(null)" (saved)="onSaved($event)" (stale)="vessels.reload()" />
    }
  `,
  styles: `
    :host { display: block; }
    .lead { margin: -8px 0 16px; max-width: 80ch; font-size: 14px; color: var(--text-2); }
    .bar { display: flex; align-items: center; gap: 4px; flex-wrap: wrap; margin-bottom: 16px; padding: 8px 12px; }
    .month .input { width: 180px; }
    .done { margin-left: auto; font-size: 13px; color: var(--text-1); span { display: inline-flex; align-items: center; gap: 6px; } .icon { color: var(--good-text); } }
    .stale { opacity: 0.6; }
    .table-wrap { overflow-x: auto; }
    .vs th, .vs td { vertical-align: top; }
    .vs tbody th { font-weight: 500; }
    .ship { display: block; font-weight: 600; white-space: nowrap; }
    .key { display: block; font-size: 12px; color: var(--text-3); font-family: ui-monospace, Consolas, monospace; }
    .nowrap { white-space: nowrap; }
    .period { font-weight: 600; }
    .tag { display: inline-block; margin-left: 6px; padding: 0 6px; border: 1px solid var(--border-strong); border-radius: 4px; font-size: 11px; font-weight: 600; color: var(--text-2); }
    .sub { display: block; font-size: 12px; color: var(--text-3); }
    .reason { max-width: 32ch; white-space: normal; overflow-wrap: anywhere; color: var(--text-2); }
    .moved > * { color: var(--text-2); }
    .act { text-align: right; }
    .act .btn { white-space: nowrap; }
    .empty { display: grid; gap: 8px; padding: 32px 16px; text-align: center; color: var(--text-2); p { margin: 0; } }
    .skel { height: 44px; margin-top: 8px; border-radius: 8px; background: var(--surface-2); }
    @media (max-width: 600px) { .month .input { width: 150px; } .done { margin-left: 0; flex-basis: 100%; } }
  `,
})
export class VesselsPage {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly sync = inject(SyncService);
  private readonly state = inject(DashboardState);

  protected readonly current = vnMonth();
  private readonly params = toSignal(this.route.queryParamMap, { requireSync: true });
  protected readonly month = computed(() => {
    const m = this.params().get('thang') ?? '';
    return isMonth(m) && m <= this.current ? m : this.current;
  });
  protected readonly prev = computed(() => addMonths(this.month(), -1));
  protected readonly next = computed(() => addMonths(this.month(), 1));

  protected readonly vessels = httpResource<VesselVisit[]>(() => ({ url: '/api/sync/vessels', params: { month: this.month() } }));
  protected readonly list = computed(() => (this.vessels.hasValue() ? this.vessels.value() : null));
  protected readonly failure = computed(() => (this.vessels.error() ? loadError(this.vessels.error()) : null));
  protected readonly neverSynced = computed(() => this.state.meta.hasValue() && !this.state.meta.value().lastSyncAt);
  protected readonly summary = computed(() => {
    const l = this.list();
    if (!l) return null;
    const manual = l.filter(v => v.isManual).length;
    return `${l.length} chuyến · ${manual} sửa tay`;
  });

  protected readonly editing = signal<VesselVisit | null>(null);
  protected readonly done = signal<string | null>(null);

  protected readonly label = displayMonth;
  protected readonly time = vnDateTime;
  /** null: người xem không có quyền Sản lượng nên API không trả số; hiện "—", không phải 0. */
  protected n(v: number | null | undefined, decimals = 0): string {
    return v == null ? '—' : v.toLocaleString('vi-VN', { minimumFractionDigits: decimals, maximumFractionDigits: decimals });
  }
  /** Cột tấn RoRo chỉ có khi API trả trường này. */
  protected readonly hasTonnes = computed(() => (this.list() ?? []).some(v => v.roroTonnes !== undefined));
  protected shipName(v: VesselVisit): string {
    return [v.shipId, v.voyage].filter(Boolean).join(' ') || v.shipKey;
  }

  protected go(step: number): void {
    this.setMonth(addMonths(this.month(), step));
  }

  protected setMonth(value: string): void {
    if (!isMonth(value)) return;
    this.done.set(null);
    void this.router.navigate([], { relativeTo: this.route, queryParams: { thang: value === this.current ? null : value }, queryParamsHandling: 'merge' });
  }

  protected onSaved(e: { visit: VesselVisit; reset: boolean }): void {
    this.editing.set(null);
    const name = this.shipName(e.visit);
    this.done.set(e.reset ? `Đã trả chuyến ${name} về kỳ mặc định ${displayMonth(e.visit.period)}.` : `Đã ghi nhận chuyến ${name} vào kỳ ${displayMonth(e.visit.period)}.`);
    this.vessels.reload();
    this.sync.periodChanged();
  }
}
