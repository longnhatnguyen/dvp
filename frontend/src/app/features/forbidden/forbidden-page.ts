import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { AuthService } from '../../core/auth';
import { Message, openableScreens, requestError, requirementLabel, requirementOf, toProblem } from '../../core/auth-rules';
import { Icon } from '../../shared/icon';

/**
 * "Bạn không có quyền xem màn này" (contract mục 10). Cùng dạng với màn "Đang phát triển": một khối giữa trang, một câu,
 * không nút. Danh sách màn được xem đã có ở menu nên không lặp lại. Không có màn nào thì cho đăng nhập tài khoản khác.
 */
@Component({
  selector: 'app-forbidden-page',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-head"><h1>{{ requested() || 'Không có quyền' }}</h1></div>

    <section class="card fb">
      <span class="fb__icon"><app-icon name="lock" [size]="22" /></span>
      <span class="fb__tag">Chưa được cấp quyền</span>
      <h2 class="fb__title">Bạn không có quyền xem màn này</h2>
      <p class="fb__text">Liên hệ quản trị hệ thống để được cấp quyền.</p>
      @if (!screens().length) {
        <div class="fb__actions">
          <button type="button" class="btn" (click)="logout()"><app-icon name="logout" [size]="16" />Đăng nhập bằng tài khoản khác</button>
        </div>
      }
      <div role="alert">@if (error(); as e) { <p class="field__error">{{ e.title }} {{ e.hint }}</p> }</div>
    </section>
  `,
  styles: `
    .fb { display: grid; justify-items: center; gap: 10px; padding: 48px 24px; text-align: center; }
    .fb__icon { display: grid; place-items: center; width: 48px; height: 48px; border-radius: 50%; background: var(--surface-2); color: var(--text-3); }
    .fb__tag {
      display: inline-flex; align-items: center; height: 22px; padding: 0 9px; border-radius: 999px;
      border: 1px solid var(--border-strong); background: var(--surface-2); color: var(--text-2);
      font-size: 12px; font-weight: 600; white-space: nowrap;
    }
    .fb__title { margin: 4px 0 0; font-size: 17px; font-weight: 650; color: var(--text-1); }
    .fb__text { margin: 0; max-width: 60ch; font-size: 14px; line-height: 1.6; color: var(--text-2); }
    .fb__actions { display: flex; flex-wrap: wrap; justify-content: center; gap: 8px; margin-top: 6px; }
  `,
})
export class ForbiddenPage {
  /** Query `?trang=`: đường dẫn vừa bị chặn. Chỉ hiện tên màn khi FE biết đường dẫn đó, không in lại chuỗi người dùng gõ. */
  readonly trang = input<string>();

  private readonly auth = inject(AuthService);
  protected readonly me = this.auth.me;

  protected readonly requested = computed(() => requirementLabel(requirementOf('/' + (this.trang() ?? ''))));
  protected readonly screens = computed(() => openableScreens(this.me()));
  protected readonly error = signal<Message | null>(null);

  protected async logout(): Promise<void> {
    try {
      await this.auth.logout();
    } catch (err) {
      this.error.set(requestError(toProblem(err), 'Chưa đăng xuất được.'));
    }
  }
}
