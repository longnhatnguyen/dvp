import { ChangeDetectionStrategy, Component, ElementRef, Injector, afterNextRender, computed, inject } from '@angular/core';
import { AuthService } from '../core/auth';
import { errorKind, toProblem, visibleTabs } from '../core/auth-rules';
import { DashboardState } from '../core/dashboard-state';
import { exportSourceText, lastSyncText } from '../core/data-source';
import { Dashboard, Report, TabId } from '../core/models';
import { PersonalData } from '../core/personal';
import { favoriteTabs, moveFavorite, pickFavorites } from '../core/personal-rules';
import { LIVE_TABS, TABS } from '../core/tabs';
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
      @if (!items().length) {
        <div class="card fav-empty">
          <app-icon name="star" [size]="22" />
          <div>
            <p class="fav-empty__title">Chưa có báo cáo yêu thích</p>
            <p class="fav-empty__text">Bấm ngôi sao trên thẻ báo cáo để thêm vào đây.</p>
          </div>
        </div>
      } @else {
        <section class="report-grid fav-grid" aria-label="Báo cáo yêu thích">
          @for (it of items(); track it.id; let i = $index, last = $last) {
            <div class="fav-item">
              <p class="fav-item__from">{{ tabLabel(it.tab) }}</p>
              <app-report-card [report]="it.report" [compareLabel]="it.dash.compareLabel" [formula]="formulaOf(it.dash, it.report)"
                [direction]="directionOf(it.dash, it.report)" [source]="sourceOf(it.dash)" [loading]="loadingOf(it.tab)">
                <span cardTools class="fav-tools">
                  <button type="button" class="icon-btn" [id]="'fav-up-' + it.id" [disabled]="i === 0" (click)="move(it.id, -1)"
                    [attr.aria-label]="'Đưa lên trên: ' + it.report.title" title="Đưa lên trên"><app-icon name="up" [size]="16" /></button>
                  <button type="button" class="icon-btn" [id]="'fav-down-' + it.id" [disabled]="last" (click)="move(it.id, 1)"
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
  private readonly allowed = computed(() => visibleTabs(this.auth.me()).filter(t => LIVE_TABS.includes(t)));
  /** Tab cần gọi: có báo cáo yêu thích và được mở. */
  private readonly tabs = computed(() => favoriteTabs(this.personal.favoriteIds(), this.allowed()));

  /** Mỗi tab số liệu một nguồn; tab không cần thì không gọi API. */
  private readonly slots = LIVE_TABS.map(tab => ({
    tab,
    dash: this.state.dashboard(computed(() => (this.tabs().includes(tab) ? tab : null))),
  }));
  private readonly active = computed(() => this.slots.filter(s => this.tabs().includes(s.tab)));

  protected readonly items = computed(() => {
    const byTab: Partial<Record<TabId, Dashboard | undefined>> = {};
    for (const s of this.active()) byTab[s.tab] = s.dash.data();
    return pickFavorites(this.personal.favoriteIds(), byTab);
  });

  /** Số của tab đầu tiên có dữ liệu: nhãn kỳ, so sánh, "Cập nhật lúc" ở đầu màn (cùng kỳ cho mọi tab). */
  protected readonly first = computed(() => this.active().map(s => s.dash.data()).find(d => !!d) ?? null);
  protected readonly syncLine = computed(() => {
    const d = this.first();
    return d ? lastSyncText(d.lastSyncAt) : null;
  });

  /** Gộp trạng thái tải: danh sách yêu thích, rồi dashboard của các tab cần. */
  protected readonly load: LoadState = {
    isLoading: computed(() => this.personal.favorites.isLoading() || this.active().some(s => s.dash.resource.isLoading())),
    error: computed(() => this.personal.favorites.error() ?? this.active().map(s => shownError(s.dash.resource.error())).find(e => !!e)),
    reload: () => {
      if (this.personal.favorites.error()) this.personal.favorites.reload();
      else for (const s of this.active()) if (s.dash.resource.error()) s.dash.resource.reload();
    },
  };

  /** Có gì để hiện: danh sách đã tải, và mỗi tab cần đã có số hoặc đã báo mất quyền. */
  protected readonly hasData = computed(() => {
    if (!this.personal.favorites.hasValue()) return false;
    return this.active().every(s => !!s.dash.data() || (s.dash.resource.error() && !shownError(s.dash.resource.error())));
  });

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
    const next = moveFavorite(this.personal.favoriteIds(), this.items().map(i => i.id), id, delta);
    if (!next) return;
    this.personal.saveFavorites(next);
    // Thẻ đổi chỗ trong DOM làm mất focus: đặt lại lên nút vừa bấm, hoặc nút kia nếu thẻ đã tới đầu/cuối.
    afterNextRender(() => {
      const el = this.host.nativeElement;
      const same = el.querySelector<HTMLButtonElement>(`#${CSS.escape(`fav-${delta < 0 ? 'up' : 'down'}-${id}`)}`);
      const other = el.querySelector<HTMLButtonElement>(`#${CSS.escape(`fav-${delta < 0 ? 'down' : 'up'}-${id}`)}`);
      (same && !same.disabled ? same : other)?.focus();
    }, { injector: this.injector });
  }
}
