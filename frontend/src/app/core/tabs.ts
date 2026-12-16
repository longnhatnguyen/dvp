import { IconName } from '../shared/icon';
import { TabId } from './models';

export interface TabInfo {
  id: TabId;
  path: string;
  label: string;
  shortLabel: string;
  icon: IconName;
}

export const TABS: TabInfo[] = [
  { id: 'overview', path: 'tong-quan', label: 'Tổng quan', shortLabel: 'Tổng quan', icon: 'dashboard' },
  { id: 'throughput', path: 'san-luong', label: 'Sản lượng', shortLabel: 'Sản lượng', icon: 'container' },
  { id: 'operations', path: 'khai-thac', label: 'Hiệu suất khai thác', shortLabel: 'Khai thác', icon: 'gauge' },
  { id: 'workforce', path: 'nhan-su', label: 'Nhân sự & Lương', shortLabel: 'Nhân sự', icon: 'users' },
  { id: 'finance', path: 'tai-chinh', label: 'Tài chính', shortLabel: 'Tài chính', icon: 'wallet' },
];

export function tabPath(id: TabId): string {
  return '/' + (TABS.find(t => t.id === id)?.path ?? 'tong-quan');
}
