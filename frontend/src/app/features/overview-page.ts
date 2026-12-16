import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DashboardState } from '../core/dashboard-state';
import { Report } from '../core/models';
import { periodSummary } from '../core/period-summary';
import { tabPath } from '../core/tabs';
import { Icon } from '../shared/icon';
import { KpiTile } from '../shared/kpi-tile';
import { PageState } from '../shared/page-state';
import { ReportCard } from '../shared/report-card';

/** Tổng quan cho Ban giám đốc: 8 chỉ số chính, 2 xu hướng và danh sách việc cần chú ý. */
@Component({
  selector: 'app-overview-page',
  imports: [KpiTile, ReportCard, PageState, Icon, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './overview-page.html',
  styleUrl: './overview-page.scss',
})
export class OverviewPage {
  private readonly state = inject(DashboardState);
  protected readonly dash = this.state.dashboard(signal('overview' as const));
  protected readonly tabPath = tabPath;

  /** Câu kết luận kỳ, đi theo số liệu đang hiện (kể cả kịch bản "So với" của response). */
  protected readonly summary = computed(() => {
    const d = this.dash.data();
    return d ? periodSummary(d) : '';
  });

  /** Hiện tối đa 7 mục cần chú ý, phần còn lại mở bằng nút. API trả đủ, không âm thầm cắt bớt. */
  protected readonly alertLimit = 7;
  protected readonly showAllAlerts = signal(false);

  protected formulaOf(r: Report): string | null {
    return this.dash.data()?.kpis.find(k => k.code === r.kpiCode)?.formula ?? null;
  }
}
