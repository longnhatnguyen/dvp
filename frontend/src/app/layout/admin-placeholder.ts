import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { ADMIN_PAGES } from '../core/auth-rules';

/**
 * Giữ chỗ cho 3 trang quản trị tới khi gộp trang thật của NEYMAR-C.
 * Cần có để route quản trị tồn tại: trang đầu của tài khoản admin là /quan-tri/tai-khoan.
 */
@Component({
  selector: 'app-admin-placeholder',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page-head"><h1>{{ label }}</h1></div>
    <div class="card"><p>Trang quản trị đang được hoàn thiện.</p></div>
  `,
})
export class AdminPlaceholder {
  private readonly path = inject(ActivatedRoute).snapshot.routeConfig?.path;
  protected readonly label = ADMIN_PAGES.find(p => p.path === this.path)?.label ?? 'Quản trị';
}
