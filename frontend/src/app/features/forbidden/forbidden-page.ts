import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth';
import { Message, canOpen, openableScreens, requestError, requirementLabel, requirementOf, toProblem } from '../../core/auth-rules';
import { Icon } from '../../shared/icon';

/**
 * "Bạn không có quyền xem màn này" (contract mục 10, báo cáo UX P1-11): nói rõ lý do, liệt kê màn được xem,
 * cách xin thêm quyền. Luôn có ít nhất một đường đi tiếp.
 */
@Component({
  selector: 'app-forbidden-page',
  imports: [RouterLink, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-head"><h1>Bạn không có quyền xem màn này</h1></div>

    <section class="card forbidden">
      <p class="lead">
        <app-icon name="lock" [size]="20" />
        <span>
          @if (requested(); as label) {
            Tài khoản <b>{{ me()?.userName }}</b> chưa được cấp quyền xem <b>{{ label }}</b>.
          } @else if (screens().length) {
            Tài khoản <b>{{ me()?.userName }}</b> chưa được cấp quyền xem màn vừa mở.
          } @else {
            Tài khoản <b>{{ me()?.userName }}</b> chưa được cấp quyền xem màn nào.
          }
          Quyền xem do quản trị hệ thống cấp theo vai trò.
          @if (me()?.roles?.length) { Vai trò hiện tại: {{ me()?.roles?.join(', ') }}. } @else { Tài khoản chưa có vai trò nào. }
        </span>
      </p>

      @if (screens().length) {
        <h2>Bạn có thể xem</h2>
        <ul class="screens">
          @for (s of screens(); track s.path) {
            <li><a [routerLink]="s.path">{{ s.label }}<app-icon name="chevron" [size]="16" /></a></li>
          }
        </ul>
      }

      <h2>Cần thêm quyền?</h2>
      <p>
        Liên hệ quản trị hệ thống, cho biết tên đăng nhập <b>{{ me()?.userName }}</b> và màn cần xem.
        Quyền mới có hiệu lực trong vòng 1 phút, không cần đăng nhập lại.
      </p>
      <div class="actions">
        <button type="button" class="btn" [disabled]="checking()" (click)="recheck()">
          <app-icon name="refresh" [size]="16" />{{ checking() ? 'Đang kiểm tra…' : 'Kiểm tra lại quyền' }}
        </button>
        @if (!screens().length) {
          <button type="button" class="btn" (click)="logout()"><app-icon name="logout" [size]="16" />Đăng nhập bằng tài khoản khác</button>
        }
      </div>
      <p class="result" role="status">{{ result() }}</p>
      <div role="alert">@if (error(); as e) { <p class="field__error">{{ e.title }} {{ e.hint }}</p> }</div>
    </section>
  `,
  styles: `
    .forbidden { max-width: 680px; padding: 20px 24px; }
    .forbidden h2 { margin: 22px 0 8px; font-size: 16px; font-weight: 650; }
    .forbidden p { margin: 0; color: var(--text-2); }
    .lead { display: flex; gap: 12px; align-items: flex-start; }
    .lead app-icon { margin-top: 2px; color: var(--text-3); }
    .lead span { color: var(--text-1); }
    .screens { display: grid; gap: 2px; margin: 0; padding: 0; list-style: none; }
    .screens a {
      display: flex; align-items: center; justify-content: space-between; min-height: 44px; padding: 0 12px;
      border: 1px solid var(--border); border-radius: 8px; color: var(--text-1); font-weight: 500; text-decoration: none;
      &:hover { background: var(--surface-2); border-color: var(--border-strong); }
    }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 14px; }
    .result:empty { display: none; }
    .result { margin-top: 10px !important; font-size: 14px; }
  `,
})
export class ForbiddenPage {
  /** Query `?trang=`: đường dẫn vừa bị chặn. Chỉ hiện tên màn khi FE biết đường dẫn đó, không in lại chuỗi người dùng gõ. */
  readonly trang = input<string>();

  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly me = this.auth.me;

  protected readonly requested = computed(() => requirementLabel(requirementOf('/' + (this.trang() ?? ''))));
  protected readonly screens = computed(() => openableScreens(this.me()));
  protected readonly checking = signal(false);
  protected readonly result = signal('');
  protected readonly error = signal<Message | null>(null);

  protected async recheck(): Promise<void> {
    this.checking.set(true);
    this.result.set('');
    const me = await this.auth.load();
    this.checking.set(false);
    const target = '/' + (this.trang() ?? '');
    if (me && this.requested() && canOpen(me, target)) {
      void this.router.navigateByUrl(target);
      return;
    }
    this.result.set(this.screens().length ? 'Quyền chưa thay đổi. Danh sách trên là các màn bạn đang được xem.' : 'Quyền chưa thay đổi.');
  }

  protected async logout(): Promise<void> {
    try {
      await this.auth.logout();
    } catch (err) {
      this.error.set(requestError(toProblem(err), 'Chưa đăng xuất được.'));
    }
  }
}
