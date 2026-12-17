import { DOCUMENT, Injectable, computed, effect, inject, signal } from '@angular/core';

export type ThemeMode = 'light' | 'dark';

/** Màu cho biểu đồ — theo bảng màu dataviz đã kiểm chứng (thứ tự slot cố định, an toàn mù màu). */
export interface ChartPalette {
  dark: boolean;
  surface: string;
  ink: string;
  inkMuted: string;
  grid: string;
  axis: string;
  series: string[];
  compare: string;
  status: { good: string; warning: string; critical: string };
  positive: string;
  negative: string;
  total: string;
  sequential: string[];
}

const LIGHT: ChartPalette = {
  dark: false,
  surface: '#ffffff',
  ink: '#191919',
  inkMuted: '#5f6368',
  grid: '#e7e7e7',
  axis: '#c2c2c2',
  series: ['#257de0', '#f47230', '#00b894', '#f2a600', '#ee7fac', '#008a17', '#6a4ce2', '#ec4647'],
  compare: '#5f6368',
  status: { good: '#0aac23', warning: '#fbb315', critical: '#dc3c3d' },
  positive: '#257de0',
  negative: '#ec4647',
  total: '#0f4a96',
  sequential: ['#cce3fd', '#9dc8f7', '#6aabf1', '#338ced', '#2370cd', '#1757ac', '#0e3d7e'],
};

const DARK: ChartPalette = {
  dark: true,
  surface: '#191919',
  ink: '#efefef',
  inkMuted: '#a3a3a3',
  grid: '#303030',
  axis: '#474747',
  series: ['#338ced', '#e76624', '#00a888', '#d28e05', '#e24d8b', '#0aac23', '#9887ef', '#eb6263'],
  compare: '#a3a3a3',
  status: { good: '#0aac23', warning: '#fbb315', critical: '#dc3c3d' },
  positive: '#338ced',
  negative: '#eb6263',
  total: '#84b9f3',
  sequential: ['#0e3d7e', '#1757ac', '#2370cd', '#338ced', '#6aabf1', '#9dc8f7', '#cce3fd'],
};

/**
 * Chỉ lưu khi người dùng tự bấm đổi. Khoá cũ `dvp-theme` bị ghi ở mọi lần mở app theo cài đặt hệ điều hành,
 * nên không phân biệt được lựa chọn thật; bỏ khoá đó để mọi người về giao diện sáng mặc định.
 */
const STORAGE_KEY = 'dvp-theme-choice';
const LEGACY_KEY = 'dvp-theme';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly document = inject(DOCUMENT);

  readonly mode = signal<ThemeMode>(this.initialMode());
  readonly palette = computed(() => (this.mode() === 'dark' ? DARK : LIGHT));

  constructor() {
    effect(() => {
      const mode = this.mode();
      this.document.documentElement.dataset['theme'] = mode;
    });
  }

  toggle(): void {
    this.mode.update(m => (m === 'dark' ? 'light' : 'dark'));
    try {
      localStorage.setItem(STORAGE_KEY, this.mode());
    } catch {
      /* Không lưu được thì chỉ đổi trong phiên này. */
    }
  }

  private initialMode(): ThemeMode {
    let saved: string | null = null;
    try {
      localStorage.removeItem(LEGACY_KEY);
      saved = localStorage.getItem(STORAGE_KEY);
    } catch {
      /* Trình duyệt chặn bộ nhớ thì dùng mặc định. */
    }
    if (saved === 'light' || saved === 'dark') return saved;
    // Sáng là mặc định, không theo cài đặt hệ điều hành; người dùng tự chuyển sang tối khi cần.
    return 'light';
  }
}
