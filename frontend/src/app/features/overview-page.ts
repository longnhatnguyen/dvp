import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DashboardState } from '../core/dashboard-state';
import { exportSourceText, lastSyncText, periodIsEmpty } from '../core/data-source';
import { Dashboard, Report } from '../core/models';
import { alertDetail, periodSummary } from '../core/period-summary';
import { tabPath } from '../core/tabs';
import { Icon } from '../shared/icon';
import { KpiTile } from '../shared/kpi-tile';
import { PageState } from '../shared/page-state';
import { PeriodEmpty } from '../shared/period-empty';
import { ReportCard } from '../shared/report-card';

/** Số mục "Cần chú ý" hiện sẵn: vừa một hàng ở máy tính. Phần còn lại mở bằng nút "+N mục". */
const ALERTS_SHOWN = 4;

/**
 * KPI chưa thuộc module có dữ liệu (Function List, CR7 17/12): Tổng quan chỉ hiện Container (và RoRo khi có).
 * API v1.6 vẫn trả doanh thu và năng suất lao động; lọc theo mã để không vỡ khi API v1.7 bỏ hẳn.
 */
const HIDDEN_KPIS = new Set(['revenue', 'teu_per_worker']);

/** Tổng quan cho Ban giám đốc: kết luận kỳ, việc cần chú ý, các chỉ số chính, rồi xu hướng sản lượng. */
@Component({
  selector: 'app-overview-page',
  imports: [KpiTile, ReportCard, PageState, Icon, RouterLink, PeriodEmpty],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './overview-page.html',
  styleUrl: './overview-page.scss',
})
export class OverviewPage {
  private readonly state = inject(DashboardState);
  private readonly raw = this.state.dashboard(signal('overview' as const));
  /** Số của màn sau khi bỏ KPI của module chưa có dữ liệu; mọi phần dưới đọc từ đây. */
  protected readonly dash = {
    resource: this.raw.resource,
    data: computed<Dashboard | undefined>(() => {
      const d = this.raw.data();
      return d && { ...d, kpis: d.kpis.filter(k => !HIDDEN_KPIS.has(k.code)) };
    }),
  };
  /** Đang tải số của kỳ mới: từng khối hiện khung xương. */
  protected readonly loading = computed(() => this.dash.resource.isLoading() && !this.dash.resource.error());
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

  protected readonly sourceOf = exportSourceText;

  /** "Cập nhật lúc …" lấy từ `lastSyncAt` (contract v1.6: mọi màn đều là số TOS). */
  protected readonly syncLine = computed(() => {
    const d = this.dash.data();
    return d ? lastSyncText(d.lastSyncAt) : null;
  });

  protected readonly empty = computed(() => {
    const d = this.dash.data();
    return !!d && periodIsEmpty(d);
  });
  /** Mọi ô KPI là null: câu kết luận và ô "—" không nói được gì, thay bằng một khối gọn. */
  protected readonly kpisEmpty = computed(() => {
    const k = this.dash.data()?.kpis ?? [];
    return k.length > 0 && k.every(x => x.value == null);
  });

  protected formulaOf(r: Report): string | null {
    return this.dash.data()?.kpis.find(k => k.code === r.kpiCode)?.formula ?? null;
  }
}
