import { NgTemplateOutlet } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth';
import { DashboardState } from '../../core/dashboard-state';
import { vnDateTime } from '../../core/data-source';
import { Icon } from '../../shared/icon';
import { MonthInput } from '../../shared/month-input';
import { Pager } from '../../shared/pager';
import { DEFAULT_PAGE_SIZE, parsePaging } from '../../shared/pager-rules';
import { loadError } from '../admin/admin-api';
import { PeriodForm } from './period-form';
import { SyncService } from './sync-api';
import {
  DEFAULT_VESSEL_ORDER, VesselPage, VesselSort, VesselVisit, addMonths, displayMonth, isMonth, parseVesselOrder, toggleVesselOrder, vesselNumber,
  vnMonth,
} from './sync-rules';

/** Contract mục 12.1: mặc định 50 dòng. */
const PAGE_SIZE = DEFAULT_PAGE_SIZE;

/**
 * Kỳ ghi nhận chuyến tàu (contract v1.4 mục 12.3): chuyến có kỳ ghi nhận hoặc kỳ mặc định là tháng đang xem.
 * Tháng, bộ lọc, trang và cách sắp nằm trên URL (`?thang=2026-11&hang=MSC&q=ASTL&page=2&size=100&sort=operator&dir=desc`)
 * để chia sẻ link và để nút Back trả lại đúng chỗ.
 */
@Component({
  selector: 'app-vessels-page',
  imports: [Icon, RouterLink, PeriodForm, MonthInput, Pager, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrls: ['../admin/admin-shared.scss'],
  template: `
    <div class="page-head">
      <h1>Kỳ ghi nhận chuyến tàu</h1>
      @if (summary(); as s) { <span class="page-head__period">{{ s }}</span> }
      @if (vessels.isLoading()) { <span class="page-head__busy" role="status"><span class="spinner" aria-hidden="true"></span>{{ list() ? 'Đang cập nhật…' : 'Đang tải…' }}</span> }
    </div>
    <p class="lead">
      Số theo tháng gom theo kỳ ghi nhận của chuyến. Mặc định là tháng tàu rời cầu. Chuyến giáp tháng có thể chuyển sang kỳ khác
      (tháng tàu làm hàng, hoặc tháng gần kỳ mặc định), kèm lý do. Đồng bộ TOS không ghi đè kỳ đã sửa tay.
    </p>

    <form class="card bar" role="search" aria-label="Lọc chuyến tàu" (submit)="$event.preventDefault()">
      <div class="field">
        <span class="field__label" aria-hidden="true">Tháng ghi nhận</span>
        <div class="mnav">
          <button type="button" class="icon-btn" (click)="go(-1)" [attr.aria-label]="'Tháng trước: ' + label(prev())"><app-icon name="chevronLeft" /></button>
          <app-month-input class="month" label="Tháng ghi nhận" [value]="month()" [max]="current" (valueChange)="setMonth($event)" />
          <button type="button" class="icon-btn" (click)="go(1)" [disabled]="month() >= current" [attr.aria-label]="'Tháng sau: ' + label(next())"><app-icon name="chevron" /></button>
        </div>
      </div>
      <label class="field">
        <span class="field__label">Hãng</span>
        <input class="input" type="search" name="hang" autocomplete="off" autocapitalize="characters" spellcheck="false" translate="no"
          placeholder="vd. MSC" [value]="operator()" (input)="type('hang', $any($event.target).value)"
          (keydown.enter)="commit('hang', $any($event.target).value)" (blur)="commit('hang', $any($event.target).value)" />
      </label>
      <label class="field">
        <span class="field__label">Mã chuyến chứa</span>
        <input class="input" type="search" name="q" autocomplete="off" autocapitalize="characters" spellcheck="false" translate="no"
          placeholder="vd. ASTL" [value]="q()" (input)="type('q', $any($event.target).value)"
          (keydown.enter)="commit('q', $any($event.target).value)" (blur)="commit('q', $any($event.target).value)" />
      </label>
      <div role="status" class="done">
        @if (done(); as m) { <span><app-icon name="good" [size]="16" />{{ m }}</span> }
      </div>
    </form>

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
        @for (i of [1, 2, 3, 4, 5, 6]; track i) { <div class="skel skel-block"></div> }
      </div>
    } @else if (page()!.total === 0) {
      <div class="card empty">
        @if (hasFilters()) {
          <p><b>Không có chuyến nào khớp bộ lọc</b> trong tháng {{ label(month()) }}.</p>
          <div><button type="button" class="btn" (click)="clearFilters()">Xoá lọc hãng và mã chuyến</button></div>
        } @else if (neverSynced()) {
          <p><b>Không có chuyến tàu nào ghi nhận trong tháng {{ label(month()) }}.</b></p>
          <p>Chưa đồng bộ TOS lần nào. Bấm <b>Đồng bộ dữ liệu</b> ở thanh trên cùng để lấy số chuyến tàu.</p>
        } @else {
          <p><b>Không có chuyến tàu nào ghi nhận trong tháng {{ label(month()) }}.</b></p>
          <p>Có thể tháng này chưa được đồng bộ, hoặc TOS không có tác nghiệp.</p>
        }
      </div>
    } @else {
      <section class="card" [attr.aria-busy]="vessels.isLoading()" aria-labelledby="vs-title">
        <h2 id="vs-title" class="sr-only" tabindex="-1">Danh sách chuyến tàu tháng {{ label(month()) }}</h2>
        @if (vessels.error()) {
          <div class="alert" role="alert"><app-icon name="critical" [size]="18" /><p>Không tải lại được danh sách. Bảng dưới đây là kết quả trước đó.</p></div>
        }
        <div class="table-wrap">
          <table class="data-table vs">
            <thead>
              <tr>
                <ng-container *ngTemplateOutlet="sortTh; context: { col: 'shipKey', text: 'Chuyến' }" />
                <ng-container *ngTemplateOutlet="sortTh; context: { col: 'operator', text: 'Hãng' }" />
                <th scope="col">Cầu</th>
                <ng-container *ngTemplateOutlet="sortTh; context: { col: 'atd', text: 'Rời cầu' }" />
                @if (showBoxes) { <th scope="col" class="num">TEU</th><th scope="col" class="num">Cont</th> }
                @if (showRoro) { <th scope="col" class="num">Xe RoRo</th><th scope="col" class="num">Tấn RoRo</th> }
                <ng-container *ngTemplateOutlet="sortTh; context: { col: 'period', text: 'Kỳ ghi nhận' }" />
                <th scope="col"><span class="sr-only">Thao tác</span></th>
              </tr>
            </thead>
            <tbody>
              @if (vessels.isLoading()) {
                @for (i of skelRows(); track i) { <tr aria-hidden="true"><td [attr.colspan]="cols" class="skel-cell"><span class="skel-line"></span></td></tr> }
              } @else {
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
                  @if (showBoxes) { <td class="num">{{ n(v.teu) }}</td><td class="num">{{ n(v.boxes) }}</td> }
                  @if (showRoro) { <td class="num">{{ n(v.roroUnits) }}</td><td class="num">{{ n(v.roroTonnes, 1) }}</td> }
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
              }
            </tbody>
          </table>
        </div>
        <app-pager label="Phân trang chuyến tàu" [total]="page()!.total" [page]="paging().page" [pageSize]="paging().pageSize"
          (pageChange)="goPage($event)" (pageSizeChange)="setPageSize($event)" />
      </section>
    }

    <ng-template #sortTh let-col="col" let-text="text">
      <th scope="col" [attr.aria-sort]="order().sort === col ? (order().dir === 'asc' ? 'ascending' : 'descending') : null">
        <button type="button" class="sort" [class.sort--on]="order().sort === col" (click)="sortBy(col)">
          {{ text }}<span class="sort__arrow" aria-hidden="true">{{ order().sort === col ? (order().dir === 'asc' ? '↑' : '↓') : '↕' }}</span>
        </button>
      </th>
    </ng-template>

    @if (editing(); as v) {
      <app-period-form [visit]="v" (closed)="editing.set(null)" (saved)="onSaved($event)" (stale)="vessels.reload()" />
    }
  `,
  styles: `
    :host { display: block; }
    .lead { margin: -8px 0 16px; max-width: 80ch; font-size: 14px; color: var(--text-2); }
    .bar { display: flex; align-items: flex-end; gap: 12px 16px; flex-wrap: wrap; margin-bottom: 16px; padding: 12px 16px; }
    .bar .field { margin-bottom: 0; }
    .mnav { display: flex; align-items: center; gap: 4px; }
    .month { width: 170px; }
    .bar label.field { width: 170px; }
    .sort { display: inline-flex; align-items: center; gap: 4px; padding: 0; border: 0; background: none; font: inherit; color: inherit; cursor: pointer; white-space: nowrap; }
    .sort__arrow { font-size: 12px; color: var(--text-3); }
    .sort--on .sort__arrow { color: var(--text-1); }
    .sort:focus-visible { outline: 2px solid var(--brand); outline-offset: 2px; border-radius: 2px; }
    .skel-cell { padding: 14px 12px; }
    .done { margin-left: auto; font-size: 13px; color: var(--text-1); span { display: inline-flex; align-items: center; gap: 6px; } .icon { color: var(--good-text); } }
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
    .skel { height: 44px; margin-top: 8px; border-radius: 8px; }
    @media (max-width: 600px) { .month { width: 176px; } .bar label.field { flex: 1 1 140px; } .done { margin-left: 0; flex-basis: 100%; } }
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

  protected readonly operator = computed(() => (this.params().get('hang') ?? '').trim());
  protected readonly q = computed(() => (this.params().get('q') ?? '').trim());
  protected readonly order = computed(() => parseVesselOrder(this.params().get('sort'), this.params().get('dir')));
  protected readonly paging = computed(() => parsePaging(this.params().get('page'), this.params().get('size'), PAGE_SIZE));
  protected readonly hasFilters = computed(() => !!(this.operator() || this.q()));

  protected readonly vessels = httpResource<VesselPage>(() => {
    const params: Record<string, string | number> = {
      month: this.month(), page: this.paging().page, pageSize: this.paging().pageSize, sort: this.order().sort, dir: this.order().dir,
    };
    if (this.operator()) params['operator'] = this.operator();
    if (this.q()) params['q'] = this.q();
    return { url: '/api/sync/vessels', params };
  });
  protected readonly page = computed(() => (this.vessels.hasValue() ? this.vessels.value() : null));
  protected readonly list = computed(() => this.page()?.items ?? null);
  protected readonly skelRows = computed(() => Array.from({ length: Math.min(20, Math.max(5, this.list()?.length ?? 5)) }, (_, i) => i));
  protected readonly failure = computed(() => (this.vessels.error() ? loadError(this.vessels.error()) : null));
  protected readonly neverSynced = computed(() => this.state.meta.hasValue() && !this.state.meta.value().lastSyncAt);
  protected readonly summary = computed(() => {
    const p = this.page();
    return p ? `${p.total.toLocaleString('vi-VN')} chuyến${this.hasFilters() ? ' khớp bộ lọc' : ''}` : null;
  });

  protected readonly editing = signal<VesselVisit | null>(null);
  protected readonly done = signal<string | null>(null);

  protected readonly label = displayMonth;
  protected readonly time = vnDateTime;
  /**
   * Cột số chỉ hiện với người xem được màn tương ứng (contract v1.9 mục 12.3: TEU/cont theo Sản lượng, RoRo theo RoRo).
   * Không có quyền thì ẩn hẳn cột: hiện "—" làm người xem tưởng TOS không có số.
   */
  private readonly auth = inject(AuthService);
  protected readonly showBoxes = this.auth.canView('throughput');
  protected readonly showRoro = this.auth.canView('roro');
  protected readonly cols = 6 + (this.showBoxes ? 2 : 0) + (this.showRoro ? 2 : 0);
  /** null còn gặp khi quyền đổi giữa chừng: hiện "—", không phải 0. */
  protected readonly n = vesselNumber;
  protected shipName(v: VesselVisit): string {
    return [v.shipId, v.voyage].filter(Boolean).join(' ') || v.shipKey;
  }

  private typingTimer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.typingTimer));
  }

  /** Gõ xong 400 ms mới lọc, để không gọi API mỗi phím. */
  protected type(key: 'hang' | 'q', value: string): void {
    clearTimeout(this.typingTimer);
    this.typingTimer = setTimeout(() => this.commit(key, value), 400);
  }

  protected commit(key: 'hang' | 'q', value: string): void {
    clearTimeout(this.typingTimer);
    const v = value.trim();
    if (v === (key === 'hang' ? this.operator() : this.q())) return;
    this.navigate({ [key]: v || null, page: null });
  }

  protected clearFilters(): void {
    this.navigate({ hang: null, q: null, page: null });
  }

  protected sortBy(col: VesselSort): void {
    const o = toggleVesselOrder(this.order(), col);
    const isDefault = o.sort === DEFAULT_VESSEL_ORDER.sort && o.dir === DEFAULT_VESSEL_ORDER.dir;
    this.navigate({ sort: isDefault ? null : o.sort, dir: isDefault ? null : o.dir, page: null });
  }

  protected goPage(page: number): void {
    this.navigate({ page: page > 1 ? page : null });
    document.getElementById('vs-title')?.focus();
  }

  protected setPageSize(size: number): void {
    this.navigate({ size: size === PAGE_SIZE ? null : size, page: null });
  }

  private navigate(params: Record<string, string | number | null>): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: params, queryParamsHandling: 'merge' });
  }

  protected go(step: number): void {
    this.setMonth(addMonths(this.month(), step));
  }

  protected setMonth(value: string): void {
    if (!isMonth(value)) return;
    this.done.set(null);
    this.navigate({ thang: value === this.current ? null : value, page: null });
  }

  protected onSaved(e: { visit: VesselVisit; reset: boolean }): void {
    this.editing.set(null);
    const name = this.shipName(e.visit);
    this.done.set(e.reset ? `Đã trả chuyến ${name} về kỳ mặc định ${displayMonth(e.visit.period)}.` : `Đã ghi nhận chuyến ${name} vào kỳ ${displayMonth(e.visit.period)}.`);
    this.vessels.reload();
    this.sync.periodChanged();
  }
}
