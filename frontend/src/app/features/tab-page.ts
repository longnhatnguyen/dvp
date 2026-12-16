import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, input } from '@angular/core';
import { Router } from '@angular/router';
import { DashboardState } from '../core/dashboard-state';
import { Direction, Report, TabId } from '../core/models';
import { TABS } from '../core/tabs';
import { buildProfitBridge } from '../shared/chart-options';
import { KpiTile } from '../shared/kpi-tile';
import { PageState } from '../shared/page-state';
import { ReportCard } from '../shared/report-card';

/** Trang chi tiết dùng chung cho 4 tab: hàng KPI + lưới báo cáo. Tab lấy từ route data. */
@Component({
  selector: 'app-tab-page',
  imports: [KpiTile, ReportCard, PageState],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-state [resource]="dash.resource" [hasData]="!!dash.data()" [title]="title()" [periodLabel]="dash.data()?.period?.label ?? null">
      @if (dash.data(); as d) {
        <section class="kpi-grid kpi-grid--fixed" aria-label="Chỉ số chính"
          [style.--kpi-cols-md]="kpiCols(d.kpis.length).md" [style.--kpi-cols-lg]="kpiCols(d.kpis.length).lg">
          @for (k of d.kpis; track k.code) { <app-kpi-tile [kpi]="k" [compare]="d.compare" [scope]="d.scope?.departmentName ?? null" /> }
        </section>
        <section class="report-grid" aria-label="Báo cáo chi tiết">
          @for (r of reports(); track r.id) {
            <app-report-card [report]="r" [compare]="d.compare" [formula]="formulaOf(r)" [wide]="isWide(r)"
              [scope]="tab() === 'workforce' ? (d.scope?.departmentName ?? null) : null" [direction]="directionOf(r)" />
          }
        </section>
      }
    </app-page-state>
  `,
})
export class TabPage {
  readonly tab = input.required<TabId>();

  private readonly state = inject(DashboardState);
  protected readonly dash = this.state.dashboard(this.tab);
  protected readonly title = computed(() => TABS.find(t => t.id === this.tab())?.label ?? '');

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

  /** Màn Tài chính mở đầu bằng cầu lợi nhuận (P1-1), dựng ở FE từ KPI doanh thu, chi phí, lợi nhuận. */
  protected readonly reports = computed<Report[]>(() => {
    const d = this.dash.data();
    if (!d) return [];
    const bridge = d.tab === 'finance' ? buildProfitBridge(d) : null;
    return bridge ? [bridge, ...d.reports] : d.reports;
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
