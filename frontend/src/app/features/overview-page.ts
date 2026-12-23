import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, afterRenderEffect, computed, inject, signal, viewChild } from '@angular/core';
import { AuthService } from '../core/auth';
import { toProblem, errorKind } from '../core/auth-rules';
import { DashboardState } from '../core/dashboard-state';
import { exportSourceText, lastSyncText, periodIsEmpty } from '../core/data-source';
import { Report, TabId } from '../core/models';
import { periodSummary } from '../core/period-summary';
import { rangeLabel } from '../core/period-rules';
import { tabPath } from '../core/tabs';
import { leadLayout } from '../core/lead-layout';
import { KpiTile } from '../shared/kpi-tile';
import { PageState } from '../shared/page-state';
import { AccessEmpty } from '../shared/access-empty';
import { PeriodEmpty } from '../shared/period-empty';
import { ReportCard } from '../shared/report-card';

/** Tổng quan cho Ban giám đốc: kết luận kỳ, các chỉ số chính, rồi xu hướng sản lượng. */
@Component({
  selector: 'app-overview-page',
  imports: [AccessEmpty, KpiTile, ReportCard, PageState, PeriodEmpty],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './overview-page.html',
  styleUrl: './overview-page.scss',
})
export class OverviewPage {
  private readonly state = inject(DashboardState);
  /** Contract v1.7: API chỉ trả KPI Container và RoRo, FE không lọc thêm. */
  protected readonly dash = this.state.dashboard(signal('overview' as const));
  /** Đang tải số của kỳ mới: từng khối hiện khung xương. */
  protected readonly loading = computed(() => this.dash.resource.isLoading() && !this.dash.resource.error());
  protected readonly tabPath = tabPath;

  /**
   * Hai biểu đồ lấy từ màn khác (v1.30): lịch nhiệt sản lượng ngày (`tp_calendar`) và phương thức xếp dỡ (`opc_pd_cy`).
   * Chỉ gọi tab người dùng mở được; server vẫn lọc báo cáo theo quyền, không có quyền thì không có thẻ.
   */
  private readonly auth = inject(AuthService);
  private readonly extraSources = ([['throughput', 'tp_calendar'], ['opc_period', 'opc_pd_cy']] as [TabId, string][])
    .map(([tab, id]) => ({ id, dash: this.state.dashboard(computed(() => (this.auth.canView(tab) ? tab : null))) }));
  protected readonly extras = computed(() =>
    this.extraSources.flatMap(x => {
      const d = x.dash.data();
      const report = d?.reports.find(r => r.id === x.id);
      return d && report ? [{ report, dash: d, loading: x.dash.resource.isLoading() }] : [];
    }));
  /** Lỗi tải (không phải thiếu quyền) thì báo một dòng kèm nút thử lại, không im lặng giấu thẻ. */
  protected readonly extraFailed = computed(() =>
    this.extraSources.filter(x => { const e = x.dash.resource.error(); return !!e && errorKind(toProblem(e)) !== 'forbidden'; }));

  /** Câu kết luận kỳ, đi theo số liệu đang hiện (kể cả kịch bản "So với" của response). */
  protected readonly summary = computed(() => {
    const d = this.dash.data();
    return d ? periodSummary(d) : '';
  });

  protected readonly lead = computed(() => leadLayout(this.dash.data()?.kpis.map(k => k.code) ?? []));

  /** Bề rộng cột ô lớn: tính ở đây vì CSS `calc()` không nhân được đơn vị `fr`. */
  protected readonly leadFr = computed(() => { const l = this.lead(); return l ? `${l.leadFr}fr` : null; });

  /** Số cột theo số ô: 8 → 4×2, 6 → 3×2 (màn rộng ≥1500px: 6 một hàng), 5 → 5 (máy tính) hoặc 3+2, 3 → 3, 2 → 2. */
  protected readonly cols = computed(() => {
    const n = this.dash.data()?.kpis.length ?? 8;
    return {
      xl: n <= 6 ? n : 4,
      lg: n <= 5 ? n : n === 6 ? 3 : 4,
      md: n <= 3 ? n : n === 4 ? 2 : n <= 6 ? 3 : 4,
      sm: Math.min(n, 2),
    };
  });

  protected readonly sourceOf = exportSourceText;

  private readonly reportsEl = viewChild<ElementRef<HTMLElement>>('reports');

  constructor() {
    // Màn máy tính: biểu đồ cao vừa phần còn lại của khung nhìn, đọc hết Tổng quan không cần cuộn.
    const fit = () => fitChartHeight(this.reportsEl()?.nativeElement);
    afterRenderEffect(() => { this.reportsEl(); this.dash.data(); this.loading(); fit(); });
    addEventListener('resize', fit);
    inject(DestroyRef).onDestroy(() => removeEventListener('resize', fit));
  }

  /** "Cập nhật lúc …" lấy từ `lastSyncAt` (contract v1.6: mọi màn đều là số TOS). */
  protected readonly syncLine = computed(() => {
    const d = this.dash.data();
    return d ? lastSyncText(d.lastSyncAt) : null;
  });

  protected readonly empty = computed(() => {
    const d = this.dash.data();
    return !!d && periodIsEmpty(d);
  });
  /**
   * Có ô KPI nhưng mọi ô là null: câu kết luận và ô "—" không nói được gì, thay bằng một khối gọn.
   * Không có ô nào (thiếu nút "Chỉ tiêu", contract v1.9 mục 8) là chuyện quyền, không phải kỳ chưa có số.
   */
  protected readonly kpisEmpty = computed(() => {
    const k = this.dash.data()?.kpis ?? [];
    return k.length > 0 && k.every(x => x.value == null);
  });
  /** Tổng quan không có khối nào theo quyền (`kpis = []`, `reports = []`). */
  protected readonly noBlocks = computed(() => {
    const d = this.dash.data();
    return !!d && d.kpis.length === 0 && d.reports.length === 0;
  });
  /**
   * "kỳ trước 01–17/11/2026", "cùng kỳ 2025 (01/01–17/12/2025)": nhãn so sánh của API, viết thường chữ đầu để ghép giữa
   * câu. Nhãn chưa ghi ngày (cùng kỳ tháng, quý, năm, lũy kế) thì thêm khoảng `compareStart`–`compareEnd`, để người xem
   * biết kỳ so sánh dừng ở ngày nào.
   */
  protected readonly compareText = computed(() => {
    const d = this.dash.data();
    const l = d?.compareLabel ?? '';
    const span = d?.compareStart && d.compareEnd && !/\d\/\d/.test(l) ? ` (${rangeLabel(d.compareStart, d.compareEnd)})` : '';
    return l.charAt(0).toLowerCase() + l.slice(1) + span;
  });

  protected formulaOf(r: Report): string | null {
    return this.dash.data()?.kpis.find(k => k.code === r.kpiCode)?.formula ?? null;
  }
}

/** Khung nhìn thấp hơn mức này thì giữ chiều cao biểu đồ mặc định và cho cuộn: biểu đồ thấp hơn khó đọc. */
const FIT_MIN = 200;
const FIT_MAX = 440;

/**
 * Đặt `--fit-chart-h` cho hàng biểu đồ: chiều cao khung nhìn trừ phần phía trên hàng, phần khung thẻ quanh biểu đồ và lề dưới.
 * Chỉ áp ở máy tính (>1100px); điện thoại và máy tính bảng dọc vẫn cuộn như cũ.
 */
function fitChartHeight(el: HTMLElement | undefined): void {
  if (!el) return;
  const chart = el.querySelector<HTMLElement>('.chart, .skel-block');
  const card = chart?.closest<HTMLElement>('.card');
  if (innerWidth <= 1100 || !chart || !card) { el.style.removeProperty('--fit-chart-h'); return; }
  const top = el.getBoundingClientRect().top + scrollY;
  const chrome = card.offsetHeight - chart.offsetHeight;
  const room = innerHeight - top - chrome - 32; // 32: lề dưới của .content
  if (room < FIT_MIN) el.style.removeProperty('--fit-chart-h');
  else el.style.setProperty('--fit-chart-h', `${Math.min(room, FIT_MAX)}px`);
}
