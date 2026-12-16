// Kiểu dữ liệu khớp với DvpDashboard.Api/Contracts/DashboardDtos.cs

export type TabId = 'overview' | 'throughput' | 'operations' | 'workforce' | 'finance';
export type PeriodType = 'month' | 'quarter' | 'year';
export type CompareMode = 'plan' | 'yoy';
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
  status: Status;
  sparkline: (number | null)[];
  sparklineLabels: string[];
  formula: string;
  tab: TabId;
}

export type ReportKind = 'bar-vs-line' | 'line' | 'stacked-bar' | 'hbar' | 'segments' | 'calendar' | 'waterfall';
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
}

export interface Alert {
  severity: 'warning' | 'critical';
  title: string;
  detail: string;
  tab: TabId;
}

export interface Dashboard {
  tab: TabId;
  period: PeriodDto;
  compare: CompareMode;
  compareLabel: string;
  dataAsOf: string;
  simulated: boolean;
  kpis: KpiValue[];
  reports: Report[];
  alerts: Alert[];
}

export interface Meta {
  dataStart: string;
  dataEnd: string;
  defaultPeriod: PeriodDto;
  simulated: boolean;
}
