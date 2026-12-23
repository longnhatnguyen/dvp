import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, input, linkedSignal, signal, untracked, viewChild } from '@angular/core';
import { AuthService } from '../core/auth';
import { canExport, reportHasData, vnDateTime } from '../core/data-source';
import { Direction, Report } from '../core/models';
import { ThemeService } from '../core/theme';
import { buildChartOption } from './chart-options';
import { NgTemplateOutlet } from '@angular/common';
import { Echart } from './echart';
import { Icon } from './icon';
import { PersonalData } from '../core/personal';
import { PrintService } from './print';
import { RANK_NOUN, ReportRank } from './report-rank';
import { ReportMeter } from './report-meter';
import { compareLead, isCompareReport } from '../features/ops/ops-rules';
import { formatValue } from '../core/format';
import { REPORT_HELP } from '../core/report-help';
import { RouterLink } from '@angular/router';
import { MenuItem, RowMenu } from '../features/admin/row-menu';
import { ReportSegments } from './report-segments';
import { axisUnit, collapseRanked, isRanked, missingLabel, rankWithOther, topNOf } from './report-rules';
import { DEPT_REPORT_ID, TableModel, buildTable, toSheet } from './report-table';
import { toXlsx, xlsxFileName } from './xlsx';

/** Bảng tối đa bấy nhiêu dòng thì hiện ngay trong thẻ (đủ 12 tháng); dài hơn thì mở bản phóng to. */
const INLINE_TABLE_ROWS = 12;

/**
 * Thẻ báo cáo. Thao tác nằm trong menu "⋯" (contract v1.30). "Phóng to" mở bản phóng to gần toàn màn (điện thoại: toàn màn): biểu đồ lớn, nhãn đủ
 * (vd đủ 14 hãng thay cho Top 5 + "Khác") và bảng số bên dưới. Dùng `<dialog>.showModal()`: trình duyệt lo bẫy focus,
 * Esc, và trả focus về phần tử đã mở khi đóng.
 */
@Component({
  selector: 'app-report-card',
  imports: [Echart, Icon, NgTemplateOutlet, ReportMeter, ReportRank, ReportSegments, RouterLink, RowMenu],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './report-card.html',
  styleUrl: './report-card.scss',
  host: { '[class.wide]': 'wide()', '[class.print-target]': 'printing()' },
})
export class ReportCard {
  readonly report = input.required<Report>();
  /** Công thức của KPI gắn với báo cáo (nếu có) — hiện khi bấm ⓘ. */
  readonly formula = input<string | null>(null);
  readonly wide = input(false);
  /** Biểu đồ lấy chiều cao từ `--fit-chart-h` của khối cha nếu có (Tổng quan vừa một màn). */
  readonly fitHeight = input(false);
  /** Tên phòng khi số liệu của thẻ chỉ tính trên một phòng (contract mục 8, `scope`). */
  readonly scope = input<string | null>(null);
  /** Chiều tốt của KPI gắn với báo cáo (qua report.kpiCode), để tô màu cột vượt ngưỡng. */
  readonly direction = input<Direction | null>(null);
  /** Đang tải số của kỳ mới: giữ khung thẻ và tiêu đề, phần thân là khung xương cùng chiều cao. */
  readonly loading = input(false);
  /** Dòng "Nguồn số liệu" ghi vào file Excel (`exportSourceText`). */
  readonly source = input<string | null>(null);
  /** Nhãn kỳ so sánh của màn (contract v1.7 `compareLabel`), ghi vào file Excel. */
  readonly compareLabel = input<string | null>(null);
  /** Link tới màn nhập kế hoạch và định mức, kèm dòng "Chưa nhập định mức" (chỉ khi người xem sửa được). */
  readonly targetLink = input<string | null>(null);

  private readonly theme = inject(ThemeService);
  private readonly auth = inject(AuthService);
  private readonly personal = inject(PersonalData);
  private readonly print = inject(PrintService);
  private readonly dialog = viewChild<ElementRef<HTMLDialogElement>>('zoomDlg');

  protected readonly view = linkedSignal<string, 'chart' | 'table'>({
    source: () => this.report().id,
    computation: id => (id === DEPT_REPORT_ID ? 'table' : 'chart'),
  });
  protected readonly sort = signal<{ col: number; dir: 'asc' | 'desc' } | null>(null);
  protected readonly showInfo = signal(false);
  protected readonly help = computed(() => REPORT_HELP[this.report().id] ?? null);
  protected readonly zoomed = signal(false);
  /** Mở bản phóng to từ nút "Bảng": cuộn tới phần bảng số liệu. */
  private readonly zoomToTable = signal(false);

  /** Có trong danh sách Yêu thích (contract 17.2). */
  protected readonly favorite = computed(() => this.personal.favoriteSet().has(this.report().id));
  /** Danh sách yêu thích chưa đồng bộ với máy chủ thì không ghi (đang tải: khoá nút; lỗi: bấm là tải lại). */
  protected readonly favStatus = this.personal.favoriteStatus;
  protected readonly starTitle = computed(() => {
    switch (this.favStatus()) {
      case 'loading': return 'Đang tải danh sách Yêu thích…';
      case 'error': return 'Chưa tải được danh sách Yêu thích. Bấm để thử lại';
      default: return this.favorite() ? 'Bỏ khỏi Yêu thích' : 'Thêm vào Yêu thích';
    }
  });
  /** Đang in riêng thẻ này (contract 17.4). */
  protected readonly printing = computed(() => this.print.cardId() === this.report().id);

  protected readonly isEmpty = computed(() => !reportHasData(this.report()));
  /** Nút tải Excel chỉ hiện khi có quyền xuất (`report.actions` có "export", contract v1.9 mục 8). */
  protected readonly canExport = computed(() => canExport(this.report()));
  protected readonly ranked = computed(() => isRanked(this.report()));
  /** "(Top 5)" sau tiêu đề chỉ khi thực sự có phần bị gộp vào "Khác". */
  protected readonly topN = computed(() => this.ranked() && this.report().categories.length > topNOf(this.report()) + 1);
  /**
   * Thiếu số nhập tay (contract v1.19 mục 20.5): biểu đồ kế hoạch mà mọi ô kế hoạch null, hoặc cột so định mức mà
   * không có đường định mức. Ghi rõ dưới biểu đồ thay cho vẽ 0 giả.
   */
  protected readonly targetGap = computed(() => {
    const r = this.report();
    if (r.kind === 'plan-vs-actual' && !r.series.some(s => s.role === 'plan' && s.data.some(v => v != null))) return 'Chưa nhập kế hoạch';
    if (isCompareReport(r.id) && !r.thresholds?.length) return 'Chưa nhập định mức';
    return null;
  });
  protected readonly missing = computed(() => missingLabel(this.report()));

  /** Thẻ so sánh hiện tại và bình quân (20.4): dòng chốt số to dưới tiêu đề, phụ đề là đơn vị. */
  protected readonly isCompare = computed(() => isCompareReport(this.report().id));
  protected readonly lead = computed(() => {
    if (!this.isCompare()) return null;
    const r = this.report();
    const l = compareLead(r);
    return { ...l, text: l.value == null ? 'Chưa có số' : formatValue(l.value, r.format, r.decimals, r.unit) };
  });
  protected readonly meta = computed(() => {
    const r = this.report();
    return this.isCompare() ? r.unit : r.subtitle;
  });
  /** "ngày" hoặc "tháng" theo trục của biểu đồ. */
  protected readonly axisWord = computed(() => axisUnit(this.report()));

  protected readonly option = computed(() => buildChartOption(this.report(), this.theme.palette(), this.direction()));
  protected readonly table = computed(() => buildTable(this.report()));

  protected readonly rows = computed(() => this.sorted(this.table().rows));

  /** Bảng trong thẻ xếp hạng: Top N + "Khác (N)" như biểu đồ; dòng Khác luôn đứng cuối. Bản phóng to dùng `rows`. */
  protected readonly cardRows = computed(() => {
    if (!this.ranked()) return this.rows();
    const all = buildTable(collapseRanked(this.report(), topNOf(this.report()))).rows;
    if (all.length === this.table().rows.length) return this.rows();
    return [...this.sorted(all.slice(0, -1)), all[all.length - 1]];
  });

  /**
   * Bảng dài hơn {@link INLINE_TABLE_ROWS} dòng (vd theo ngày) không hiện trong thẻ, vì sẽ kéo giãn cả hàng thẻ và
   * biểu đồ bên cạnh (user 18/12): bấm "Bảng" thì mở bản phóng to ở phần bảng.
   */
  protected readonly longTable = computed(() => this.cardRows().length > INLINE_TABLE_ROWS);
  /** Kiểu đang hiện trong thẻ: bảng dài luôn hiện biểu đồ. */
  protected readonly shown = computed<'chart' | 'table'>(() => (this.view() === 'table' && !this.longTable() ? 'table' : 'chart'));

  /** Mục của menu "⋯". Phóng to, Excel, In cần có số; Excel và In cần thêm quyền xuất. */
  protected readonly menu = computed<MenuItem[]>(() => {
    const ready = !this.isEmpty() && !this.loading();
    const items: MenuItem[] = [this.shown() === 'table'
      ? { id: 'chart', label: 'Xem biểu đồ', icon: 'chart' }
      : { id: 'table', label: 'Xem bảng số liệu', icon: 'table' }];
    if (ready) items.push({ id: 'zoom', label: 'Phóng to', icon: 'expand' });
    // Đang tải danh sách thì chưa ghi được: ẩn mục, không để bấm mà không có gì xảy ra.
    if (this.favStatus() !== 'loading') items.push({ id: 'favorite', label: this.starTitle(), icon: 'star' });
    if (ready && this.canExport()) {
      items.push({ id: 'download', label: 'Tải file Excel', icon: 'download' }, { id: 'print', label: 'In / PDF', icon: 'printer' });
    }
    return items;
  });

  protected onMenu(id: string): void {
    switch (id) {
      case 'chart': this.view.set('chart'); break;
      case 'table': this.showTable(); break;
      case 'zoom': this.openZoom(); break;
      case 'favorite': this.toggleFavorite(); break;
      case 'download': this.download(); break;
      case 'print': this.printCard(); break;
    }
  }

  protected showTable(): void {
    if (!this.longTable()) return this.view.set('table');
    if (this.isEmpty() || this.loading()) return;
    this.zoomToTable.set(true);
    this.zoomed.set(true);
  }

  private sorted(rows: TableModel['rows']): TableModel['rows'] {
    const s = this.sort();
    if (!s) return rows;
    const factor = s.dir === 'asc' ? 1 : -1;
    return [...rows].sort((a, b) => {
      const x = a[s.col].raw, y = b[s.col].raw;
      if (x == null || y == null) return x == null ? 1 : -1;
      return (typeof x === 'number' && typeof y === 'number' ? x - y : String(x).localeCompare(String(y), 'vi')) * factor;
    });
  }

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

  /** Chiều cao khung biểu đồ (CSS). */
  protected readonly chartCss = computed(() => this.fitHeight() ? `var(--fit-chart-h, ${this.chartHeight()}px)` : `${this.chartHeight()}px`);

  protected readonly tableHeight = computed(() => Math.max(this.chartHeight(), 280));

  /** Thẻ xếp hạng: số mục và có phần bị gộp vào "Khác" không (để hiện "Xem tất cả N hãng"). */
  protected readonly rankInfo = computed(() => {
    const r = this.report();
    const ranked = rankWithOther(r.categories, r.series.find(s => s.role === 'actual')?.data ?? [], topNOf(r));
    return { count: ranked.count, more: !!ranked.other, noun: RANK_NOUN[r.id] ?? 'mục' };
  });

  constructor() {
    // Mở dialog sau khi @if đã dựng nó vào DOM.
    effect(() => {
      const d = this.dialog()?.nativeElement;
      if (d && !d.open) {
        d.showModal();
        if (untracked(this.zoomToTable)) {
          this.zoomToTable.set(false);
          d.querySelector('.zoom__sub')?.scrollIntoView({ block: 'start' });
        }
      }
    });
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

  protected toggleFavorite(): void {
    this.personal.toggleFavorite(this.report().id);
  }

  /** In riêng thẻ. Từ bản phóng to: đóng hộp phóng to trước, để trang in chỉ có thẻ và bảng số. */
  protected printCard(): void {
    if (!canExport(this.report())) return;
    this.closeZoom();
    this.print.printCard(this.report().id);
  }

  protected download(): void {
    const r = this.report();
    if (!canExport(r)) return;
    const me = this.auth.me();
    const now = new Date();
    const info: [string, string][] = [
      ...(r.subtitle ? [['Kỳ báo cáo', r.subtitle] as [string, string]] : []),
      ...(this.compareLabel() ? [['So sánh với', this.compareLabel()!] as [string, string]] : []),
      ...(this.scope() ? [['Phạm vi', this.scope()!] as [string, string]] : []),
      ['Người xuất', me ? `${me.fullName} (${me.userName})${me.department ? ' · ' + me.department.name : ''}` : '—'],
      ['Thời gian xuất', vnDateTime(now.toISOString())],
      ...(this.source() ? [['Nguồn số liệu', this.source()!] as [string, string]] : []),
      ...(r.note ? [['Ghi chú', r.note] as [string, string]] : []),
    ];
    const bytes = toXlsx(toSheet(this.table(), { name: r.title, title: `${r.title} · Cảng Đình Vũ`, info }));
    const blob = new Blob([bytes as BlobPart], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = xlsxFileName(r.title, r.subtitle, now);
    a.click();
    URL.revokeObjectURL(url);
  }
}
