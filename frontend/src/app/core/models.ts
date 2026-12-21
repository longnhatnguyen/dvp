// Kiểu dữ liệu khớp với DvpDashboard.Api/Contracts/DashboardDtos.cs

export type TabId = 'overview' | 'throughput' | 'roro' | 'operations' | 'gate' | 'workforce' | 'finance' | OpsTabId;
/** Contract v1.19 mục 20: màn Điều hành, chế độ Hiện tại (`*_now`, `/api/live`) và Định kỳ (`*_period`, `/api/dashboard`). */
export type OpsTabId = 'opc_now' | 'opc_period' | 'opr_now' | 'opr_period';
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

export type ReportKind =
  | 'bar-vs-line' | 'line' | 'stacked-bar' | 'hbar' | 'segments' | 'calendar'
  /** Contract v1.19 mục 20.3, 20.4. */
  | 'plan-vs-actual' | 'donut' | 'bar' | 'gauge';
/** `plan`, `ratio`: contract v1.19 (biểu đồ thực tế và kế hoạch). */
export type SeriesRole = 'actual' | 'compare' | 'part' | 'table' | 'plan' | 'ratio';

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
  /** Contract v1.19: đường định mức (`{ label: "Định mức", value }`) có thể không có `severity`; coi như `target`. */
  severity?: 'target' | 'warning' | 'critical';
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

// ----- Điều hành, chế độ Hiện tại (contract v1.19 mục 20.4) -----

export interface LiveVessel {
  shipKey: string;
  shipId: string;
  voyage: string;
  operator: string;
  berth: string;
  berthDate: string;
  lastMove: string | null;
  discharged: number;
  loaded: number;
  /** null: TOS không có số kế hoạch của tàu (container). */
  total: number | null;
  remaining: number | null;
  productivity: number | null;
  norm: number | null;
  status: 'ok' | 'slow' | 'none';
  /** Contract v1.19 mục 20.4: kế hoạch Nhập, Xuất của tàu; null khi TOS không có. Thiếu (API cũ) coi như null. */
  dischargePlan?: number | null;
  loadPlan?: number | null;
  /** Dự kiến xong (ETC), ISO; null khi không có. */
  etc?: string | null;
}

export interface LiveTruckRow {
  /** null khi không có quyền `opc.scope.plate`. */
  truckNo: string | null;
  operation: string;
  cntrNo: string;
  location: string;
  equipment: string;
  timeIn: string;
  minutes: number;
}

export interface LiveTrucks {
  /** null: chưa nhập chuẩn thời gian, danh sách là mọi xe trong cảng. */
  thresholdMinutes: number | null;
  total: number;
  showPlate: boolean;
  rows: LiveTruckRow[];
}

export interface LiveDto {
  tab: OpsTabId;
  /** Giờ của lần đồng bộ thành công gần nhất (giờ Việt Nam); null khi chưa đồng bộ. */
  asOf: string | null;
  lastSyncAt: string | null;
  kpis: KpiValue[];
  vessels: LiveVessel[] | null;
  trucks: LiveTrucks | null;
  reports: Report[];
}

// ----- Kế hoạch và định mức (contract v1.19 mục 20.5) -----

export type PlanKey = 'container_teu_plan' | 'roro_units_plan';
export type NormKey = 'container_bph' | 'gate_minutes' | 'roro_uph' | 'roro_yard_capacity';

export interface OpsTargets {
  year: number;
  plans: Record<PlanKey, (number | null)[]>;
  norms: Record<NormKey, number | null>;
  updatedAt?: string | null;
  updatedBy?: string | null;
}
