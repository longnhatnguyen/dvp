import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ThemeService } from './core/theme';

/** Gốc của app. Khung có điều hướng nằm ở layout/shell (route cha), trang đăng nhập không có khung. */
@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<router-outlet />`,
})
export class App {
  // Tạo sớm để giao diện sáng/tối áp cả cho trang đăng nhập.
  protected readonly theme = inject(ThemeService);
}
