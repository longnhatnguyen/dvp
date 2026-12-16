import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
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
