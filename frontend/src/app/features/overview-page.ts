import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DashboardState } from '../core/dashboard-state';
import { Report } from '../core/models';
import { alertDetail, periodSummary } from '../core/period-summary';
import { tabPath } from '../core/tabs';
import { Icon } from '../shared/icon';
import { KpiTile } from '../shared/kpi-tile';
import { PageState } from '../shared/page-state';
import { ReportCard } from '../shared/report-card';

/** Số mục "Cần chú ý" hiện sẵn: vừa một hàng ở máy tính. Phần còn lại mở bằng nút "+N mục". */
const ALERTS_SHOWN = 4;

/** Tổng quan cho Ban giám đốc: kết luận kỳ, việc cần chú ý, 8 chỉ số chính, rồi 2 xu hướng. */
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
  protected readonly alertDetail = alertDetail;

  /** Câu kết luận kỳ, đi theo số liệu đang hiện (kể cả kịch bản "So với" của response). */
  protected readonly summary = computed(() => {
    const d = this.dash.data();
    // Không để số và đơn vị ("1,02 tỷ", "2,3 điểm %") rơi sang hai dòng.
    return d ? periodSummary(d).replace(/(\d) (tỷ|triệu|đ|điểm)/g, '$1\u00a0$2') : '';
  });

  /** API trả đủ mọi cảnh báo, nghiêm trọng trước; giao diện thu gọn nhưng mở lại được toàn bộ. */
  protected readonly showAll = signal(false);

  protected readonly shownAlerts = computed(() => {
    const alerts = this.dash.data()?.alerts ?? [];
    return this.showAll() ? alerts : alerts.slice(0, ALERTS_SHOWN);
  });

  /** Nhãn nút mở thêm. Phần bị ẩn có mục nghiêm trọng thì nói rõ, để không mục nghiêm trọng nào bị giấu. */
  protected readonly hidden = computed(() => {
    const rest = (this.dash.data()?.alerts ?? []).slice(ALERTS_SHOWN);
    if (rest.length === 0) return null;
    const critical = rest.filter(a => a.severity === 'critical').length;
    return { label: `+${rest.length} mục${critical ? ` (${critical} nghiêm trọng)` : ''}` };
  });

  /** Số cột theo số ô: 8 → 4×2, 6 → 3×2, 5 → 5 (máy tính) hoặc 3+2, 3 → 3, 2 → 2. */
  protected readonly cols = computed(() => {
    const n = this.dash.data()?.kpis.length ?? 8;
    return {
      lg: n <= 5 ? n : n === 6 ? 3 : 4,
      md: n <= 3 ? n : n === 4 ? 2 : n <= 6 ? 3 : 4,
      sm: Math.min(n, 2),
    };
  });

  protected formulaOf(r: Report): string | null {
    return this.dash.data()?.kpis.find(k => k.code === r.kpiCode)?.formula ?? null;
  }
}
