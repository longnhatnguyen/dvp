import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, input, linkedSignal, signal, viewChild } from '@angular/core';
import { reportHasData } from '../core/data-source';
import { CompareMode, Direction, Report } from '../core/models';
import { ThemeService } from '../core/theme';
import { buildChartOption } from './chart-options';
import { NgTemplateOutlet } from '@angular/common';
import { Echart } from './echart';
import { Icon } from './icon';
import { RANK_NOUN, ReportRank } from './report-rank';
import { ReportSegments } from './report-segments';
import { TOP_N, isRanked, missingLabel, rankWithOther } from './report-rules';
import { DEPT_REPORT_ID, buildTable, toCsv } from './report-table';

/** Phần tử bấm vào thì KHÔNG mở phóng to: nút, liên kết, ô nhập, bảng (để còn bôi chọn số). */
const NO_ZOOM = 'button, a, input, select, label, summary, [role="button"], table';

/**
 * Thẻ báo cáo. Bấm vào thẻ (hoặc nút ⤢) mở bản phóng to gần toàn màn (điện thoại: toàn màn): biểu đồ lớn, nhãn đủ
 * (vd đủ 14 hãng thay cho Top 5 + "Khác") và bảng số bên dưới. Dùng `<dialog>.showModal()`: trình duyệt lo bẫy focus,
 * Esc, và trả focus về phần tử đã mở khi đóng.
 */
@Component({
  selector: 'app-report-card',
  imports: [Echart, Icon, NgTemplateOutlet, ReportRank, ReportSegments],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './report-card.html',
  styleUrl: './report-card.scss',
  host: { '[class.wide]': 'wide()' },
})
export class ReportCard {
  readonly report = input.required<Report>();
  readonly compare = input<CompareMode>('yoy');
  /** Công thức của KPI gắn với báo cáo (nếu có) — hiện khi bấm ⓘ. */
  readonly formula = input<string | null>(null);
  readonly wide = input(false);
  /** Tên phòng khi số liệu của thẻ chỉ tính trên một phòng (contract mục 8, `scope`). */
  readonly scope = input<string | null>(null);
  /** Chiều tốt của KPI gắn với báo cáo (qua report.kpiCode), để tô màu cột vượt ngưỡng. */
  readonly direction = input<Direction | null>(null);
  /** Đang tải số của kỳ mới: giữ khung thẻ và tiêu đề, phần thân là khung xương cùng chiều cao. */
  readonly loading = input(false);

  private readonly theme = inject(ThemeService);
  private readonly dialog = viewChild<ElementRef<HTMLDialogElement>>('zoomDlg');

  protected readonly view = linkedSignal<string, 'chart' | 'table'>({
    source: () => this.report().id,
    computation: id => (id === DEPT_REPORT_ID ? 'table' : 'chart'),
  });
  protected readonly sort = signal<{ col: number; dir: 'asc' | 'desc' } | null>(null);
  protected readonly showInfo = signal(false);
  protected readonly zoomed = signal(false);

  protected readonly isEmpty = computed(() => !reportHasData(this.report()));
  protected readonly ranked = computed(() => isRanked(this.report()));
  protected readonly missing = computed(() => missingLabel(this.report()));

  protected readonly option = computed(() => buildChartOption(this.report(), this.theme.palette(), this.compare(), this.direction()));
  protected readonly table = computed(() => buildTable(this.report(), this.compare()));

  protected readonly rows = computed(() => {
    const { rows } = this.table();
    const s = this.sort();
    if (!s) return rows;
    const factor = s.dir === 'asc' ? 1 : -1;
    return [...rows].sort((a, b) => {
      const x = a[s.col].raw, y = b[s.col].raw;
      if (x == null || y == null) return x == null ? 1 : -1;
      return (typeof x === 'number' && typeof y === 'number' ? x - y : String(x).localeCompare(String(y), 'vi')) * factor;
    });
  });

  protected toggleSort(col: number): void {
    const current = this.sort();
    const numeric = this.table().columns[col].numeric;
    const first = numeric ? 'desc' : 'asc';
    this.sort.set(current?.col === col ? { col, dir: current.dir === 'asc' ? 'desc' : 'asc' } : { col, dir: first });
  }

  protected ariaSort(col: number): 'ascending' | 'descending' | 'none' {
    const s = this.sort();
    return s?.col === col ? (s.dir === 'asc' ? 'ascending' : 'descending') : 'none';
  }

  protected readonly chartHeight = computed(() => {
    const r = this.report();
    if (r.kind === 'hbar') return Math.max(160, r.categories.length * 38 + (r.thresholds?.length ? 40 : 16));
    if (r.kind === 'calendar') return (r.calendar?.length ?? 0) > 100 ? 200 : 300;
    return 280;
  });

  protected readonly tableHeight = computed(() => Math.max(this.chartHeight(), 280));

  /** Thẻ xếp hạng: số mục và có phần bị gộp vào "Khác" không (để hiện "Xem tất cả N hãng"). */
  protected readonly rankInfo = computed(() => {
    const r = this.report();
    const ranked = rankWithOther(r.categories, r.series.find(s => s.role === 'actual')?.data ?? [], TOP_N);
    return { count: ranked.count, more: !!ranked.other, noun: RANK_NOUN[r.id] ?? 'mục' };
  });

  constructor() {
    // Mở dialog sau khi @if đã dựng nó vào DOM.
    effect(() => {
      const d = this.dialog()?.nativeElement;
      if (d && !d.open) d.showModal();
    });
  }

  /** Bấm vào thẻ: mở phóng to, trừ khi bấm vào nút, liên kết, bảng, hoặc đang bôi chọn chữ. */
  protected onCardClick(e: MouseEvent): void {
    if (this.loading() || this.isEmpty()) return;
    const t = e.target as Element | null;
    if (t?.closest(NO_ZOOM)) return;
    if (getSelection()?.toString()) return;
    this.zoomed.set(true);
  }

  protected openZoom(): void {
    this.zoomed.set(true);
  }

  protected closeZoom(): void {
    this.dialog()?.nativeElement.close();
  }

  /** Bấm nền (vùng ngoài khung nội dung của dialog) thì đóng. */
  protected onDialogClick(e: MouseEvent): void {
    if (e.target === e.currentTarget) this.closeZoom();
  }

  protected download(): void {
    const blob = new Blob([toCsv(this.table())], { type: 'text/csv;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `${this.report().id}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  }
}
