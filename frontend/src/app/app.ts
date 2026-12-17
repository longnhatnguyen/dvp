import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth';
import { ThemeService } from './core/theme';
import { Icon } from './shared/icon';
import { ThemeToggle } from './shared/theme-toggle';

/** Gốc của app. Khung có điều hướng nằm ở layout/shell (route cha), trang đăng nhập không có khung. */
@Component({
  selector: 'app-root',
  imports: [RouterOutlet, Icon, ThemeToggle],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (auth.unavailable()) {
      <main class="auth-page">
        <app-theme-toggle />
        <section class="auth-card" role="alert" aria-labelledby="offline-title">
          <div class="auth-brand">
            <img src="logo.png" alt="" width="44" height="44" />
            <div><b>Cảng Đình Vũ</b><span>Dashboard điều hành</span></div>
          </div>
          <h1 id="offline-title">Không kết nối được máy chủ</h1>
          <p class="auth-lead">Chưa kiểm tra được phiên đăng nhập. Kiểm tra mạng rồi thử lại; bạn không cần đăng nhập lại.</p>
          <button type="button" class="btn btn--primary btn--block" [disabled]="retrying()" (click)="retry()">
            <app-icon name="refresh" [size]="16" />{{ retrying() ? 'Đang thử lại…' : 'Thử lại' }}
          </button>
        </section>
      </main>
    } @else {
      <router-outlet />
    }
  `,
})
export class App {
  // Tạo sớm để giao diện sáng/tối áp cả cho trang đăng nhập.
  protected readonly theme = inject(ThemeService);
  protected readonly auth = inject(AuthService);
  protected readonly retrying = signal(false);

  protected async retry(): Promise<void> {
    this.retrying.set(true);
    await this.auth.retryStartup();
    this.retrying.set(false);
  }
}
