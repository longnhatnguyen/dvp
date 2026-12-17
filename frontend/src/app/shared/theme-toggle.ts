import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ThemeService } from '../core/theme';
import { Icon } from './icon';

/** Nút đổi sáng/tối cho các trang không có khung điều hướng (đăng nhập, đổi mật khẩu, mất kết nối). */
@Component({
  selector: 'app-theme-toggle',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button type="button" class="theme-toggle" (click)="theme.toggle()"
      [attr.aria-label]="theme.mode() === 'dark' ? 'Chuyển sang giao diện sáng' : 'Chuyển sang giao diện tối'"
      [attr.title]="theme.mode() === 'dark' ? 'Giao diện sáng' : 'Giao diện tối'">
      <app-icon [name]="theme.mode() === 'dark' ? 'sun' : 'moon'" [size]="20" />
    </button>
  `,
})
export class ThemeToggle {
  protected readonly theme = inject(ThemeService);
}
