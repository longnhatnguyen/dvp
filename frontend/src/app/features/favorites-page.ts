import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject, linkedSignal } from '@angular/core';
import { AuthService } from '../core/auth';
import { errorKind, toProblem, visibleTabs } from '../core/auth-rules';
import { DashboardState } from '../core/dashboard-state';
import { exportSourceText, lastSyncText, vnDateTime } from '../core/data-source';
import { Dashboard, LiveDto, Report, TabId } from '../core/models';
import { PersonalData } from '../core/personal';
import { favoriteTabs, pickFavorites } from '../core/personal-rules';
import { FAVORITE_TABS, LIVE_NOW_TABS, TABS } from '../core/tabs';
import { Icon } from '../shared/icon';
import { LoadState, PageState } from '../shared/page-state';
import { ReportCard } from '../shared/report-card';

/** Lỗi đáng báo trên màn: 403 của một tab nghĩa là mất quyền, thẻ của tab đó chỉ không hiện (contract 17.3). */
function shownError(err: unknown): unknown {
  if (!err) return undefined;
  return errorKind(toProblem(err)) === 'forbidden' ? undefined : err;
}

/**
 * Màn Yêu thích (contract v1.15 mục 17.3): các thẻ báo cáo đã gắn sao ở mọi module, theo bộ lọc kỳ đang chọn, đúng thứ
 * tự người dùng xếp. Chỉ gọi dashboard của tab có báo cáo yêu thích và được mở; thẻ không có trong response thì bỏ qua.
 * Đổi thứ tự bằng nút lên/xuống (bàn phím dùng được), không kéo thả.
 */
@Component({
  selector: 'app-favorites-page',
  imports: [Icon, PageState, ReportCard],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-state [resource]="load" [hasData]="hasData()" title="Yêu thích" [periodLabel]="first()?.period?.label ?? null"
      [syncLine]="syncLine()" [compareLabel]="first()?.compareLabel ?? null">
      @if (failed().length) {
        <!-- Một phần tab lỗi (mạng, 5xx): vẫn hiện thẻ của tab đã tải, báo phần lỗi kèm thử lại. -->
        <div class="card error-box fav-partial" role="alert">
          <app-icon name="critical" [size]="20" />
          <div>
            <b>Chưa tải được số liệu của: {{ failedLabels() }}</b>
            <p>Thẻ yêu thích của phần này tạm ẩn. Thử lại, hoặc chọn kỳ khác.</p>
          </div>
          <button type="button" class="btn" (click)="retryFailed()"><app-icon name="refresh" [size]="16" />Thử lại</button>
        </div>
      }
      @if (!items().length && !failed().length) {
        <div class="card fav-empty">
          <app-icon name="star" [size]="22" />
          <div>
            <p class="fav-empty__title">Chưa có báo cáo yêu thích</p>
            <p class="fav-empty__text">Mở menu ⋯ trên thẻ báo cáo, chọn "Thêm vào Yêu thích".</p>
          </div>
        </div>
      } @else if (items().length) {
        <section class="report-grid fav-grid" aria-label="Báo cáo yêu thích">
          @for (it of items(); track it.id; let i = $index, last = $last) {
            <div class="fav-item">
              <p class="fav-item__from">{{ tabLabel(it.tab) }}</p>
              <app-report-card [report]="it.report" [compareLabel]="it.dash.compareLabel" [formula]="formulaOf(it.dash, it.report)"
                [direction]="directionOf(it.dash, it.report)" [source]="sourceOf(it.dash)" [loading]="loadingOf(it.tab)">
                <span cardTools class="fav-tools">
                  <button type="button" class="icon-btn" [id]="'fav-up-' + it.id" [disabled]="i === 0 || !ready()" (click)="move(it.id, -1)"
                    [attr.aria-label]="'Đưa lên trên: ' + it.report.title" title="Đưa lên trên"><app-icon name="up" [size]="16" /></button>
                  <button type="button" class="icon-btn" [id]="'fav-down-' + it.id" [disabled]="last || !ready()" (click)="move(it.id, 1)"
                    [attr.aria-label]="'Đưa xuống dưới: ' + it.report.title" title="Đưa xuống dưới"><app-icon name="down" [size]="16" /></button>
                </span>
              </app-report-card>
            </div>
          }
        </section>
      }
    </app-page-state>
  `,
  styles: `
    .fav-grid { margin-top: 0; }
    .fav-partial { margin-bottom: var(--gap); }
    .fav-item { display: grid; grid-template-rows: auto 1fr; gap: 4px; min-width: 0; }
    .fav-item__from { margin: 0; font-size: 12px; font-weight: 600; color: var(--text-3); }
    .fav-tools { display: inline-flex; gap: 2px; padding-right: 4px; margin-right: 2px; border-right: 1px solid var(--border); }
    .fav-empty { display: flex; align-items: center; gap: 14px; color: var(--text-3); }
    .fav-empty__title { margin: 0; font-size: 15px; font-weight: 600; color: var(--text-1); }
    .fav-empty__text { margin: 2px 0 0; font-size: 14px; color: var(--text-2); }
  `,
})
export class FavoritesPage {
  private readonly state = inject(DashboardState);
  private readonly personal = inject(PersonalData);
  private readonly auth = inject(AuthService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  /** Tab số liệu được mở. */
  private readonly allowed = computed(() => visibleTabs(this.auth.me()).filter(t => FAVORITE_TABS.includes(t)));
  /** Tab cần gọi: có báo cáo yêu thích và được mở. */
  private readonly tabs = computed(() => favoriteTabs(this.personal.favoriteIds(), this.allowed()));

  /** Mỗi tab số liệu một nguồn; tab không cần thì không gọi API. */
  private readonly slots = FAVORITE_TABS.map(tab => ({
    tab,
    live: LIVE_NOW_TABS.includes(tab),
    dash: LIVE_NOW_TABS.includes(tab) ? this.liveSlot(tab) : this.state.dashboard(computed(() => (this.tabs().includes(tab) ? tab : null))),
  }));

  /**
   * Màn Hiện tại (v1.19 mục 20.4): `GET /api/live/{tab}`, không theo kỳ. Đưa về cùng dạng với dashboard để dùng chung
   * thẻ: không có kỳ, không có so sánh; `dataAsOf` là giờ số liệu. 401/403 thì xoá số như DashboardState.
   */
  private liveSlot(tab: TabId) {
    const res = httpResource<LiveDto>(() => (this.tabs().includes(tab) ? `/api/live/${tab}` : undefined));
    const data = linkedSignal<{ v: LiveDto | undefined; err: unknown }, Dashboard | undefined>({
      source: () => ({ v: res.hasValue() ? res.value() : undefined, err: res.error() }),
      computation: ({ v, err }, prev) => {
        const kind = err ? errorKind(toProblem(err)) : null;
        if (kind === 'unauthenticated' || kind === 'forbidden' || kind === 'must_change') return undefined;
        if (!v) return prev?.value;
        return { tab, compare: 'yoy', compareLabel: '', dataAsOf: v.asOf ? vnDateTime(v.asOf) : '', simulated: false, kpis: v.kpis, reports: v.reports, alerts: [], lastSyncAt: v.lastSyncAt } as unknown as Dashboard;
      },
    });
    return { resource: { isLoading: res.isLoading, error: res.error, reload: () => res.reload() }, data };
  }
  private readonly active = computed(() => this.slots.filter(s => this.tabs().includes(s.tab)));

  /** Tab lỗi mạng/5xx (không tính 403): thẻ của tab đó tạm ẩn, không hiện số cũ như số kỳ mới. */
  protected readonly failed = computed(() => this.active().filter(s => !!shownError(s.dash.resource.error())));
  protected readonly failedLabels = computed(() => this.failed().map(s => this.tabLabel(s.tab)).join(', '));

  protected readonly items = computed(() => {
    const byTab: Partial<Record<TabId, Dashboard | undefined>> = {};
    for (const s of this.active()) if (!shownError(s.dash.resource.error())) byTab[s.tab] = s.dash.data();
    return pickFavorites(this.personal.favoriteIds(), byTab);
  });

  /** Số của tab đầu tiên có dữ liệu: nhãn kỳ, so sánh, "Cập nhật lúc" ở đầu màn (cùng kỳ cho mọi tab). */
  protected readonly first = computed(() => this.active().filter(s => !s.live).map(s => s.dash.data()).find(d => !!d) ?? this.active().map(s => s.dash.data()).find(d => !!d) ?? null);
  protected readonly syncLine = computed(() => {
    const d = this.first();
    return d ? lastSyncText(d.lastSyncAt) : null;
  });

  /** Mọi tab cần đều lỗi mạng/5xx: cả màn báo lỗi kèm thử lại (PageState). */
  private readonly allFailed = computed(() => this.active().length > 0 && this.failed().length === this.active().length);

  /** Gộp trạng thái tải: danh sách yêu thích, rồi dashboard của các tab cần. Lỗi một phần tab báo riêng trên màn. */
  protected readonly load: LoadState = {
    isLoading: computed(() => this.personal.favorites.isLoading() || this.active().some(s => s.dash.resource.isLoading())),
    error: computed(() => this.personal.favorites.error() ?? (this.allFailed() ? this.failed()[0].dash.resource.error() : undefined)),
    reload: () => {
      if (this.personal.favorites.error()) this.personal.favorites.reload();
      else this.retryFailed();
    },
  };

  /** Có gì để hiện: danh sách đã tải, mỗi tab cần đã có số hoặc đã báo lỗi, và không phải mọi tab đều lỗi. */
  protected readonly hasData = computed(() => {
    if (!this.personal.favorites.hasValue() || this.allFailed()) return false;
    return this.active().every(s => !!s.dash.data() || !!s.dash.resource.error());
  });

  protected retryFailed(): void {
    for (const s of this.failed()) s.dash.resource.reload();
  }

  /** Đổi chỗ chỉ khi danh sách đã đồng bộ với máy chủ (C1). */
  protected readonly ready = computed(() => this.personal.favoriteStatus() === 'ready');

  protected readonly sourceOf = exportSourceText;

  protected loadingOf(tab: TabId): boolean {
    const s = this.slots.find(x => x.tab === tab);
    return !!s && s.dash.resource.isLoading() && !s.dash.resource.error();
  }

  protected tabLabel(tab: TabId): string {
    return TABS.find(t => t.id === tab)?.label ?? '';
  }

  protected formulaOf(d: Dashboard, r: Report): string | null {
    return d.kpis.find(k => k.code === r.kpiCode)?.formula ?? null;
  }

  protected directionOf(d: Dashboard, r: Report) {
    return d.kpis.find(k => k.code === r.kpiCode)?.direction ?? null;
  }

  protected move(id: string, delta: -1 | 1): void {
    if (!this.personal.moveFavorite(id, this.items().map(i => i.id), delta)) return;
    // Thẻ đổi chỗ trong DOM làm mất focus: đặt lại lên nút vừa bấm, hoặc nút kia nếu thẻ đã tới đầu/cuối.
    afterNextRender(() => {
      const el = this.host.nativeElement;
      const same = el.querySelector<HTMLButtonElement>(`#${CSS.escape(`fav-${delta < 0 ? 'up' : 'down'}-${id}`)}`);
      const other = el.querySelector<HTMLButtonElement>(`#${CSS.escape(`fav-${delta < 0 ? 'down' : 'up'}-${id}`)}`);
      (same && !same.disabled ? same : other)?.focus();
    }, { injector: this.injector });
  }
}
