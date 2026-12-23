import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, input } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { DashboardState } from '../core/dashboard-state';
import { exportSourceText, lastSyncText, periodIsEmpty } from '../core/data-source';
import { AuthService } from '../core/auth';
import { Direction, Report, TabId } from '../core/models';
import { CONTAINER_TABS, NAV_ACTIVE, TABS } from '../core/tabs';
import { KpiTile } from '../shared/kpi-tile';
import { PageState } from '../shared/page-state';
import { AccessEmpty } from '../shared/access-empty';
import { PeriodEmpty } from '../shared/period-empty';
import { ReportCard } from '../shared/report-card';

/** Trang chi tiết dùng chung cho các tab con của module Container và màn RoRo: hàng KPI + lưới báo cáo. Tab lấy từ route data. */
@Component({
  selector: 'app-tab-page',
  imports: [AccessEmpty, KpiTile, ReportCard, PageState, PeriodEmpty, RouterLink, RouterLinkActive],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (subTabs().length > 1) {
      <nav class="subnav" aria-label="Trang chi tiết">
        @for (t of subTabs(); track t.id) {
          <a class="subnav__item" [routerLink]="'/' + t.path" routerLinkActive="active" [routerLinkActiveOptions]="activeOpts" ariaCurrentWhenActive="page" queryParamsHandling="preserve">{{ t.label }}</a>
        }
      </nav>
    }
    <app-page-state [resource]="dash.resource" [hasData]="!!dash.data()" [title]="title()" [periodLabel]="dash.data()?.period?.label ?? null"
      [syncLine]="syncLine()" [compareLabel]="dash.data()?.compareLabel ?? null">
      @if (dash.data(); as d) {
        @if (noBlocks()) {
          <app-access-empty [screen]="title()" />
        } @else if (empty() && !loading()) {
          <app-period-empty [periodLabel]="d.period.label" [whole]="true" />
        } @else {
        @if (!d.kpis.length) {
          <!-- Không có nút "Chỉ tiêu" (contract v1.9 mục 8): chỉ có báo cáo, không có hàng ô KPI. -->
        } @else if (kpisEmpty() && !loading()) {
          <app-period-empty [periodLabel]="d.period.label" />
        } @else {
        <section class="kpi-grid kpi-grid--fixed" aria-label="Chỉ số chính"
          [style.--kpi-cols-md]="kpiCols(d.kpis.length).md" [style.--kpi-cols-lg]="kpiCols(d.kpis.length).lg">
          @for (k of d.kpis; track k.code) { <app-kpi-tile [kpi]="k" [compareLabel]="d.compareLabel" [scope]="d.scope?.departmentName ?? null" [loading]="loading()" /> }
        </section>
        }
        <section class="report-grid" aria-label="Báo cáo chi tiết">
          @for (r of reports(); track r.id) {
            <app-report-card [report]="r" [compareLabel]="d.compareLabel" [formula]="formulaOf(r)" [source]="sourceOf(d)" [wide]="isWide(r)"
              [scope]="tab() === 'workforce' ? (d.scope?.departmentName ?? null) : null" [direction]="directionOf(r)" [loading]="loading()" />
          }
        </section>
        }
      }
    </app-page-state>
  `,
  styles: `
    .subnav { display: flex; gap: 4px; margin: -4px 0 14px; box-shadow: inset 0 -1px var(--border); overflow: auto hidden; scrollbar-width: none; }
    .subnav__item {
      display: inline-flex; align-items: center; min-height: 40px; padding: 0 12px;
      border-bottom: 2px solid transparent; color: var(--text-2); font-size: 14px; font-weight: 500; text-decoration: none; white-space: nowrap;
      &:hover { color: var(--text-1); }
      &.active { color: var(--text-1); font-weight: 600; border-bottom-color: var(--brand-accent); }
    }
    @media (pointer: coarse) { .subnav__item { min-height: 44px; } }
    @media (min-width: 901px) { .subnav { display: none; } }
  `,
})
export class TabPage {
  readonly tab = input.required<TabId>();
  protected readonly activeOpts = NAV_ACTIVE;

  private readonly state = inject(DashboardState);
  protected readonly dash = this.state.dashboard(this.tab);
  protected readonly title = computed(() => TABS.find(t => t.id === this.tab())?.label ?? '');
  private readonly auth = inject(AuthService);
  /** Sản lượng, Hiệu suất khai thác mà người xem được phép; chỉ hiện dạng tab trên điện thoại. */
  protected readonly subTabs = computed(() =>
    CONTAINER_TABS.includes(this.tab()) ? TABS.filter(t => CONTAINER_TABS.includes(t.id) && this.auth.canView(t.id)) : [],
  );
  /** Đang tải số của kỳ mới: các khối hiện khung xương thay cho số cũ. */
  protected readonly loading = computed(() => this.dash.resource.isLoading() && !this.dash.resource.error());

  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  /** Lượt điều hướng đã xử lý liên kết sâu, để đổi bộ lọc sau đó không cuộn lại. */
  private handledNavigation = -1;

  constructor() {
    // Liên kết sâu (P1-2): ô KPI hoặc mục "Cần chú ý" gửi đích qua navigation state. Sau khi số liệu của tab này
    // tải xong thì tìm thẻ theo reportId, rồi theo kpiCode (contract mục 8), cuộn tới, viền nhấn 2 giây và đặt focus.
    // Không có thẻ khớp thì chỉ chuyển tab.
    effect(() => {
      const nav = this.router.lastSuccessfulNavigation();
      const d = this.dash.data();
      if (!nav || nav.id === this.handledNavigation || !d || d.tab !== this.tab() || this.dash.resource.isLoading()) return;
      this.handledNavigation = nav.id;
      const focus = nav.extras.state?.['dvpFocus'] as { reportId?: string | null; kpiCode?: string | null } | undefined;
      if (!focus) return;
      const reports = this.reports();
      const target =
        (focus.reportId && reports.find(r => r.id === focus.reportId)) || (focus.kpiCode && reports.find(r => r.kpiCode === focus.kpiCode));
      if (!target) return;
      // Effect chạy trước khi view cập nhật, và app zoneless có thể không render thêm lượt nào (afterNextRender sẽ chờ
      // mãi), nên đợi theo khung hình tới khi thẻ có trong DOM.
      this.reveal(`card-${target.id}`, 20);
    });
  }

  private reveal(id: string, triesLeft: number): void {
    const el = this.host.nativeElement.querySelector<HTMLElement>(`#${CSS.escape(id)}`);
    if (!el) {
      if (triesLeft > 0) requestAnimationFrame(() => this.reveal(id, triesLeft - 1));
      return;
    }
    const reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;
    el.scrollIntoView({ block: 'center', behavior: reduce ? 'auto' : 'smooth' });
    el.focus({ preventScroll: true });
    el.classList.add('is-target');
    setTimeout(() => el.classList.remove('is-target'), 2000);
  }

  protected readonly reports = computed<Report[]>(() => this.dash.data()?.reports ?? []);

  /** Kỳ chưa có số (API trả 200 rỗng): một khối gọn thay cho ô "—" và thẻ trống. */
  protected readonly empty = computed(() => {
    const d = this.dash.data();
    return !!d && periodIsEmpty({ kpis: d.kpis, reports: this.reports() });
  });
  /** Màn xem được nhưng vai trò không có chỉ tiêu hay báo cáo nào ở đây (contract v1.9 mục 8). */
  protected readonly noBlocks = computed(() => {
    const d = this.dash.data();
    return !!d && d.kpis.length === 0 && d.reports.length === 0;
  });
  protected readonly kpisEmpty = computed(() => {
    const k = this.dash.data()?.kpis ?? [];
    return k.length > 0 && k.every(x => x.value == null);
  });

  protected readonly sourceOf = exportSourceText;

  /** Contract v1.6: mọi màn có `lastSyncAt`. */
  protected readonly syncLine = computed(() => {
    const d = this.dash.data();
    return d ? lastSyncText(d.lastSyncAt) : null;
  });

  protected formulaOf(r: Report): string | null {
    return this.dash.data()?.kpis.find(k => k.code === r.kpiCode)?.formula ?? null;
  }

  protected directionOf(r: Report): Direction | null {
    return this.dash.data()?.kpis.find(k => k.code === r.kpiCode)?.direction ?? null;
  }

  /** 8 chỉ số → 2 hàng × 4; 6 → 1 hàng (màn lớn) hoặc 2 × 3; 5 → 1 hàng. */
  protected kpiCols(n: number): { md: number; lg: number } {
    return { md: n === 8 ? 4 : n === 6 ? 3 : n, lg: n === 8 ? 4 : n };
  }

  protected isWide(r: Report): boolean {
    return r.kind === 'calendar' && (r.calendar?.length ?? 0) > 100;
  }
}
