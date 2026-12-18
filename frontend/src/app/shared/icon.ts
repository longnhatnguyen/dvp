import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

// Biểu tượng nét từ bộ Lucide (giấy phép ISC), nhúng sẵn để không phụ thuộc gói ngoài.
interface Shape {
  p?: string;
  c?: [number, number, number];
  r?: [number, number, number, number, number];
}

const ICONS = {
  // Trang quản trị (phase 3c). check/close/lock/key/chevronLeft trùng tên với 3a/3b: khi gộp giữ một bản.
  adminPlus: [{ p: 'M5 12h14' }, { p: 'M12 5v14' }],
  adminSearch: [{ c: [11, 11, 8] }, { p: 'm21 21-4.3-4.3' }],
  adminPencil: [{ p: 'M21.17 6.81a1 1 0 0 0-3.98-3.99L3.84 16.17a2 2 0 0 0-.5.83l-1.32 4.35a.5.5 0 0 0 .62.62l4.35-1.32a2 2 0 0 0 .83-.5z' }, { p: 'm15 5 4 4' }],
  adminTrash: [{ p: 'M3 6h18' }, { p: 'M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6' }, { p: 'M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2' }, { p: 'M10 11v6' }, { p: 'M14 11v6' }],
  lock: [{ r: [3, 11, 18, 11, 2] }, { p: 'M7 11V7a5 5 0 0 1 10 0v4' }],
  adminUnlock: [{ r: [3, 11, 18, 11, 2] }, { p: 'M7 11V7a5 5 0 0 1 9.9-1' }],
  key: [{ p: 'm15.5 7.5 2.3 2.3a1 1 0 0 0 1.4 0l2.1-2.1a1 1 0 0 0 0-1.4L19 4' }, { p: 'm21 2-9.6 9.6' }, { c: [7.5, 15.5, 5.5] }],
  adminMore: [{ c: [12, 12, 1] }, { c: [19, 12, 1] }, { c: [5, 12, 1] }],
  adminCopy: [{ r: [8, 8, 14, 14, 2] }, { p: 'M4 16c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h10c1.1 0 2 .9 2 2' }],
  check: [{ p: 'M20 6 9 17l-5-5' }],
  close: [{ p: 'M18 6 6 18' }, { p: 'm6 6 12 12' }],
  chevronLeft: [{ p: 'm15 18-6-6 6-6' }],
  chevronRight: [{ p: 'm9 18 6-6-6-6' }],
  chevronsLeft: [{ p: 'm11 17-5-5 5-5' }, { p: 'm18 17-5-5 5-5' }],
  chevronsRight: [{ p: 'm6 17 5-5-5-5' }, { p: 'm13 17 5-5-5-5' }],
  calendar: [{ r: [3, 4, 18, 18, 2] }, { p: 'M16 2v4' }, { p: 'M8 2v4' }, { p: 'M3 10h18' }],
  dashboard: [{ r: [3, 3, 7, 9, 1] }, { r: [14, 3, 7, 5, 1] }, { r: [14, 12, 7, 9, 1] }, { r: [3, 16, 7, 5, 1] }],
  container: [
    { p: 'M22 7.7c0-.6-.4-1.2-.8-1.5l-6.3-3.9a1.72 1.72 0 0 0-1.7 0l-10.3 6c-.5.2-.9.8-.9 1.4v6.6c0 .5.4 1.2.8 1.5l6.3 3.9a1.72 1.72 0 0 0 1.7 0l10.3-6c.5-.3.9-1 .9-1.5Z' },
    { p: 'M10 21.9V14L2.1 9.1' }, { p: 'm10 14 11.9-6.9' }, { p: 'M14 19.8v-8.1' }, { p: 'M18 17.5V9.4' },
  ],
  gauge: [{ p: 'm12 14 4-4' }, { p: 'M3.34 19a10 10 0 1 1 17.32 0' }],
  users: [
    { p: 'M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2' }, { c: [9, 7, 4] },
    { p: 'M22 21v-2a4 4 0 0 0-3-3.87' }, { p: 'M16 3.13a4 4 0 0 1 0 7.75' },
  ],
  wallet: [
    { p: 'M19 7V4a1 1 0 0 0-1-1H5a2 2 0 0 0 0 4h15a1 1 0 0 1 1 1v4h-3a2 2 0 0 0 0 4h3a1 1 0 0 0 1-1v-2a1 1 0 0 0-1-1' },
    { p: 'M3 5v14a2 2 0 0 0 2 2h15a1 1 0 0 0 1-1v-4' },
  ],
  sun: [
    { c: [12, 12, 4] }, { p: 'M12 2v2' }, { p: 'M12 20v2' }, { p: 'm4.93 4.93 1.41 1.41' }, { p: 'm17.66 17.66 1.41 1.41' },
    { p: 'M2 12h2' }, { p: 'M20 12h2' }, { p: 'm6.34 17.66-1.41 1.41' }, { p: 'm19.07 4.93-1.41 1.41' },
  ],
  moon: [{ p: 'M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z' }],
  info: [{ c: [12, 12, 10] }, { p: 'M12 16v-4' }, { p: 'M12 8h.01' }],
  table: [{ p: 'M12 3v18' }, { r: [3, 3, 18, 18, 2] }, { p: 'M3 9h18' }, { p: 'M3 15h18' }],
  chart: [{ p: 'M3 3v16a2 2 0 0 0 2 2h16' }, { p: 'M18 17V9' }, { p: 'M13 17V5' }, { p: 'M8 17v-3' }],
  download: [{ p: 'M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4' }, { p: 'm7 10 5 5 5-5' }, { p: 'M12 15V3' }],
  good: [{ c: [12, 12, 10] }, { p: 'm9 12 2 2 4-4' }],
  warning: [{ p: 'm21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3' }, { p: 'M12 9v4' }, { p: 'M12 17h.01' }],
  critical: [
    { p: 'M12 16h.01' }, { p: 'M12 8v4' },
    { p: 'M15.312 2a2 2 0 0 1 1.414.586l4.688 4.688A2 2 0 0 1 22 8.688v6.624a2 2 0 0 1-.586 1.414l-4.688 4.688a2 2 0 0 1-1.414.586H8.688a2 2 0 0 1-1.414-.586l-4.688-4.688A2 2 0 0 1 2 15.312V8.688a2 2 0 0 1 .586-1.414l4.688-4.688A2 2 0 0 1 8.688 2z' },
  ],
  up: [{ p: 'm5 12 7-7 7 7' }, { p: 'M12 19V5' }],
  down: [{ p: 'M12 5v14' }, { p: 'm19 12-7 7-7-7' }],
  chevron: [{ p: 'm9 18 6-6-6-6' }],
  refresh: [
    { p: 'M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8' }, { p: 'M21 3v5h-5' },
    { p: 'M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16' }, { p: 'M8 16H3v5' },
  ],
  anchor: [{ p: 'M12 22V8' }, { p: 'M5 12H2a10 10 0 0 0 20 0h-3' }, { c: [12, 5, 3] }],
  // --- phase 3a --- NEYMAR-A thêm icon ngay dưới dòng này
  eye: [
    { p: 'M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0' },
    { c: [12, 12, 3] },
  ],
  'eye-off': [
    { p: 'M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49' },
    { p: 'M14.084 14.158a3 3 0 0 1-4.242-4.242' },
    { p: 'M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143' },
    { p: 'm2 2 20 20' },
  ],
  circle: [{ c: [12, 12, 9] }],
  logout: [{ p: 'm16 17 5-5-5-5' }, { p: 'M21 12H9' }, { p: 'M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4' }],
  user: [{ c: [12, 8, 5] }, { p: 'M20 21a8 8 0 0 0-16 0' }],
  shield: [
    { p: 'M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z' },
  ],
  history: [{ p: 'M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8' }, { p: 'M3 3v5h5' }, { p: 'M12 7v5l4 2' }],
  scope: [
    { p: 'M10 20a1 1 0 0 0 .553.895l2 1A1 1 0 0 0 14 21v-7a2 2 0 0 1 .517-1.341L21.74 4.67A1 1 0 0 0 21 3H3a1 1 0 0 0-.742 1.67l7.225 7.989A2 2 0 0 1 10 14z' },
  ],

  // --- phase 3b --- NEYMAR-B thêm icon ngay dưới dòng này
  chevronDown: [{ p: 'm6 9 6 6 6-6' }],
  expand: [{ p: 'M15 3h6v6' }, { p: 'M9 21H3v-6' }, { p: 'm21 3-7 7' }, { p: 'm3 21 7-7' }],
  car: [
    { p: 'M19 17h2c.6 0 1-.4 1-1v-3c0-.9-.7-1.7-1.5-1.9C18.7 10.6 16 10 16 10s-1.3-1.4-2.2-2.3c-.5-.4-1.1-.7-1.8-.7H5c-.6 0-1.1.4-1.4.9l-1.4 2.9A3.7 3.7 0 0 0 2 12v4c0 .6.4 1 1 1h2' },
    { c: [7, 17, 2] }, { p: 'M9 17h6' }, { c: [17, 17, 2] },
  ],
  package: [
    { p: 'M11 21.73a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73z' },
    { p: 'M12 22V12' }, { p: 'm3.3 7 7.703 4.734a2 2 0 0 0 1.994 0L20.7 7' }, { p: 'm7.5 4.27 9 5.15' },
  ],
  // Lucide "settings": bánh răng của màn "Đang phát triển".
  gear: [
    { p: 'M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z' },
    { c: [12, 12, 3] },
  ],
} satisfies Record<string, Shape[]>;

export type IconName = keyof typeof ICONS;

@Component({
  selector: 'app-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { 'aria-hidden': 'true', class: 'icon' },
  template: `
    <svg viewBox="0 0 24 24" [attr.width]="size()" [attr.height]="size()" fill="none" stroke="currentColor"
      stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
      @for (s of shapes(); track $index) {
        @if (s.p; as d) { <svg:path [attr.d]="d" /> }
        @else if (s.c; as c) { <svg:circle [attr.cx]="c[0]" [attr.cy]="c[1]" [attr.r]="c[2]" /> }
        @else if (s.r; as r) { <svg:rect [attr.x]="r[0]" [attr.y]="r[1]" [attr.width]="r[2]" [attr.height]="r[3]" [attr.rx]="r[4]" /> }
      }
    </svg>
  `,
  styles: `:host { display: inline-flex; flex: none; line-height: 0; }`,
})
export class Icon {
  readonly name = input.required<IconName>();
  readonly size = input(18);
  protected readonly shapes = computed<Shape[]>(() => ICONS[this.name()]);
}
