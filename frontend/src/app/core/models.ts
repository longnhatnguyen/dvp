// Kiểu dữ liệu khớp với DvpDashboard.Api/Contracts/DashboardDtos.cs

export type TabId = 'overview' | 'throughput' | 'roro' | 'operations' | 'workforce' | 'finance';
/** Contract v1.8 mục 15.1. `realtime`, `shift` chưa làm: FE không gửi. */
export type PeriodType = 'day' | 'week' | 'month' | 'quarter' | 'year' | 'mtd' | 'qtd' | 'ytd' | 'custom';
/** Contract v1.7 mục 15.2. `plan` chưa có: FE không gửi. */
export type CompareMode = 'prev' | 'yoy';
export type ValueFormat = 'number' | 'percent' | 'currency';
export type Status = 'good' | 'warning' | 'critical' | 'none';
export type Direction = 'HigherBetter' | 'LowerBetter' | 'Neutral';

export interface PeriodDto {
  type: PeriodType;
  year: number;
  index: number;
  label: string;
  start: string;
  end: string;
  partial: boolean;
  /** Contract v1.7 mục 15.3. */
  basis?: 'recording' | 'workDate';
}

export interface KpiValue {
  code: string;
  name: string;
  unit: string;
  format: ValueFormat;
  decimals: number;
  direction: Direction;
  value: number | null;
  target: number | null;
  targetLabel: string;
  previous: number | null;
  /** Contract v1.6: chỉ KPI có ngưỡng cố định mới có good/warning/critical; còn lại "none" (không đánh giá, tô trung tính). */
  status: Status | null;
  sparkline: (number | null)[];
  sparklineLabels: string[];
  formula: string;
  tab: TabId;
  /** Contract v1.6: luôn "tos". */
  source?: DataSource;
  /** "fixed": ngưỡng cố định (`targetLabel = "Ngưỡng"`); null: không có mốc. */
  targetSource?: 'fixed' | null;
}

/** Contract v1.6: mọi số lấy từ TOS đã đồng bộ. */
export type DataSource = 'tos';

export type ReportKind = 'bar-vs-line' | 'line' | 'stacked-bar' | 'hbar' | 'segments' | 'calendar';
export type SeriesRole = 'actual' | 'compare' | 'part' | 'table';

export interface Series {
  name: string;
  role: SeriesRole;
  data: (number | null)[];
  unit?: string | null;
  format?: ValueFormat | null;
  decimals?: number | null;
}

export interface Threshold {
  label: string;
  value: number;
  severity: 'target' | 'warning' | 'critical';
}

export interface SegmentGroup {
  label: string;
  unit: string;
  parts: { name: string; value: number }[];
}

export interface Report {
  id: string;
  title: string;
  subtitle: string | null;
  kind: ReportKind;
  unit: string;
  format: ValueFormat;
  decimals: number;
  categories: string[];
  series: Series[];
  highlight?: number[] | null;
  thresholds?: Threshold[] | null;
  groups?: SegmentGroup[] | null;
  calendar?: { date: string; value: number }[] | null;
  kpiCode?: string | null;
  note?: string | null;
  /** Contract v1.4 mục 8: nguồn của chuỗi thực hiện. */
  source?: DataSource | null;
  /** Contract v1.9 mục 8: thao tác người xem được làm, luôn có "view". Thiếu (API cũ) thì như đủ quyền. */
  actions?: string[] | null;
}

export interface Alert {
  severity: 'warning' | 'critical';
  title: string;
  /** Câu đã định dạng sẵn ở API; chỉ dùng làm dự phòng khi thiếu các trường số bên dưới. */
  detail: string;
  tab: TabId;
  // Contract mục 8, bổ sung 16/12. Tuỳ chọn để FE vẫn chạy với API chưa có các trường này.
  /** Có ở cảnh báo sinh từ KPI. */
  kpiCode?: string | null;
  /** Có ở cảnh báo sinh từ một báo cáo (khu bãi, cẩu): id của thẻ báo cáo. */
  reportId?: string | null;
  value?: number | null;
  reference?: number | null;
  /** Contract v1.6: chỉ còn "threshold". */
  referenceKind?: 'threshold' | null;
  unit?: string | null;
  format?: ValueFormat | null;
  decimals?: number | null;
  /** Nguồn số của cảnh báo (CR7, phase 2 sau review). */
  source?: DataSource | null;
}

/** Contract mục 8: khác null khi số liệu chỉ tính trên phòng của người xem. */
export interface DashboardScope {
  departmentCode: string;
  departmentName: string;
}

export interface Dashboard {
  tab: TabId;
  period: PeriodDto;
  compare: CompareMode;
  compareLabel: string;
  /** Contract v1.7: khoảng so sánh. */
  compareStart?: string;
  compareEnd?: string;
  /** Contract v1.7 mục 15.4: trục của biểu đồ theo thời gian. */
  axis?: 'day' | 'month';
  dataAsOf: string;
  simulated: boolean;
  kpis: KpiValue[];
  reports: Report[];
  alerts: Alert[];
  scope?: DashboardScope | null;
  /** Contract v1.4: giờ UTC lần đồng bộ TOS thành công gần nhất. Chỉ có ở overview, throughput; null nếu chưa đồng bộ. */
  lastSyncAt?: string | null;
}

export interface Meta {
  dataStart: string;
  dataEnd: string;
  defaultPeriod: PeriodDto;
  simulated: boolean;
  lastSyncAt?: string | null;
  /** Contract v1.7 mục 15.5. */
  periodTypes?: PeriodType[];
  compareModes?: CompareMode[];
  maxCustomDays?: number;
}
