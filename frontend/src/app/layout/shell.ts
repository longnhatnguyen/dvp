import { ChangeDetectionStrategy, Component, DOCUMENT, DestroyRef, ElementRef, afterNextRender, computed, inject, viewChild } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { AuthService } from '../core/auth';
import { FAVORITES_PATH, TARGETS_PAGE, canEditTargets, canOpen, canSync, pathOf, visibleAdminPages, visibleSyncPages, visibleTabs } from '../core/auth-rules';
import { CONTAINER_TABS, LIVE_TABS, ModuleInfo, NAV_ACTIVE, TABS, visibleModules, OPS_MODULES } from '../core/tabs';
import { Icon, IconName } from '../shared/icon';
import { SyncButton } from '../features/sync/sync-button';
import { FilterBar } from './filter-bar';
import { OpsBar } from '../features/ops/ops-bar';
import { MenuLink, ShellMenu } from './shell-menu';

/** Theo `AdminPage.key` (contract v1.16 mục 18.6). */
export const ADMIN_ICONS: Record<string, IconName> = {
  users: 'user', groups: 'users', roles: 'shield', org: 'building', 'login-history': 'logIn', audit: 'history', settings: 'gear',
};
/** Theo đường dẫn của SYNC_PAGES và TARGETS_PAGE. */
const DATA_ICONS: Record<string, IconName> = { 'quan-tri/dong-bo': 'refresh', 'quan-tri/ky-ghi-nhan': 'anchor', [TARGETS_PAGE.path]: 'gauge' };

/** Khung sau đăng nhập: điều hướng theo quyền, thanh trên cùng, menu người dùng. Route cha của mọi màn trong app. */
@Component({
  selector: 'app-shell',
  imports: [NgTemplateOutlet, RouterOutlet, RouterLink, RouterLinkActive, FilterBar, OpsBar, Icon, ShellMenu, SyncButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  protected readonly navActive = NAV_ACTIVE;
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  private readonly url = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map(e => e.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );

  /** Menu theo module của Function List, chỉ có mục được phép (không có mục xám, báo cáo UX mục 4). */
  protected readonly modules = computed<ModuleInfo[]>(() => visibleModules(visibleTabs(this.auth.me()), this.auth.me()?.modules));
  /** Menu con của Tổng quan (contract v1.30): hai trang chi tiết mà các ô ở Tổng quan dẫn tới, theo quyền xem. */
  protected readonly overviewPages = computed(() => TABS.filter(t => CONTAINER_TABS.includes(t.id) && this.auth.canView(t.id)));
  /** Đang ở Tổng quan hoặc trang con của nó: điện thoại hiện hàng menu con. */
  protected readonly inOverview = computed(() => {
    const path = pathOf(this.url()).replace(/^\/+/, '');
    return path === 'tong-quan' || this.overviewPages().some(t => t.path === path);
  });
  /**
   * Nhóm "Dữ liệu": đồng bộ TOS và kỳ ghi nhận theo `data.sync` (contract v1.9); "Kế hoạch và định mức" theo
   * `data.targets`, ngay sau "Đồng bộ" (v1.19 mục 20.5).
   */
  protected readonly dataPages = computed<MenuLink[]>(() => {
    const me = this.auth.me();
    const pages = [...visibleSyncPages(me)];
    if (canEditTargets(me)) pages.splice(Math.min(1, pages.length), 0, TARGETS_PAGE);
    return pages.map(p => ({ key: p.path, path: p.path, navLabel: p.navLabel, icon: DATA_ICONS[p.path] ?? 'refresh' }));
  });
  /** Nhóm "Quản trị": các trang theo `me.admin`, thứ tự contract v1.16 mục 18.6. */
  protected readonly adminPages = computed<MenuLink[]>(() =>
    visibleAdminPages(this.auth.me()).map(p => ({ key: p.key, path: p.path, navLabel: p.navLabel, icon: ADMIN_ICONS[p.key] ?? 'shield' })),
  );
  /** Trang dữ liệu và quản trị: trên điện thoại nằm trong menu tài khoản khi thanh đáy đã dành cho module. */
  protected readonly extraLinks = computed(() => [...this.adminPages(), ...this.dataPages()]);
  protected readonly canSync = computed(() => canSync(this.auth.me()));
  /**
   * Thanh đáy trên điện thoại chỉ gồm module đã có số; module "Đang phát triển" chuyển vào menu tài khoản.
   * Tài khoản chỉ có module chưa có số thì giữ nguyên các module đó.
   */
  protected readonly barModules = computed(() => {
    const live = this.modules().filter(m => !m.soon);
    return new Set((live.length ? live : this.modules()).map(m => m.key));
  });
  /** Mục "Yêu thích" (contract 17.3): khi `me.tabs` có ít nhất 1 tab số liệu. */
  protected readonly favorites = computed(() => canOpen(this.auth.me(), FAVORITES_PATH));
  protected readonly hasOverview = computed(() => this.modules().some(m => m.key === 'overview'));
  /** Menu tài khoản trên điện thoại: Yêu thích, module không có trên thanh đáy, rồi trang dữ liệu, quản trị. */
  protected readonly menuLinks = computed<MenuLink[]>(() => {
    if (!this.modules().length) return [];
    const more = this.modules().filter(m => !this.barModules().has(m.key));
    const fav: MenuLink[] = this.favorites() ? [{ key: 'favorites', path: FAVORITES_PATH.slice(1), navLabel: 'Yêu thích', icon: 'star' }] : [];
    return [...fav, ...more.map(m => ({ key: m.key, path: m.path, navLabel: m.soon ? `${m.label} (đang phát triển)` : m.label, icon: m.icon })), ...this.extraLinks()];
  });
  /** Số cột của thanh đáy; tài khoản không có module nào thì là các trang dữ liệu, quản trị. */
  protected readonly mobileCount = computed(() => this.barModules().size || this.extraLinks().length);

  /** Màn số liệu đang mở; bộ lọc kỳ chỉ có ở màn đã có số (Tổng quan, Container). */
  protected readonly dataTab = computed(() => {
    const path = pathOf(this.url()).replace(/^\/+/, '');
    return TABS.find(t => t.path === path && LIVE_TABS.includes(t.id)) ?? null;
  });

  /** Màn Yêu thích cũng có thanh lọc kỳ (số theo bộ lọc đang chọn, contract 17.3). */
  protected readonly onFavorites = computed(() => pathOf(this.url()) === FAVORITES_PATH);

  /** Màn Điều hành đang mở: bộ chọn của nó nằm trong thanh trên (contract v1.30). */
  protected readonly opsScreen = computed(() => {
    const path = pathOf(this.url()).replace(/^\/+/, '');
    for (const m of OPS_MODULES) {
      if (path === `${m.path}/hien-tai`) return { module: m.module, mode: 'now' as const };
      if (path === `${m.path}/dinh-ky`) return { module: m.module, mode: 'period' as const };
    }
    return null;
  });

  private readonly topbar = viewChild.required<ElementRef<HTMLElement>>('topbar');

  constructor() {
    // P1-13: scroll-padding bằng chiều cao phần dính, để Tab/Shift+Tab không đưa focus xuống dưới thanh dính.
    const root = inject(DOCUMENT).documentElement;
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      const bar = this.topbar().nativeElement;
      const nav = bar.ownerDocument.querySelector<HTMLElement>('.sidebar');
      const sync = () => {
        root.style.setProperty('--sticky-top', `${bar.offsetHeight}px`);
        const fixedNav = nav && getComputedStyle(nav).position === 'fixed';
        root.style.setProperty('--sticky-bottom', fixedNav ? `${nav.offsetHeight}px` : '0px');
      };
      const observer = new ResizeObserver(sync);
      observer.observe(bar);
      if (nav) observer.observe(nav);
      sync();
      destroyRef.onDestroy(() => {
        observer.disconnect();
        root.style.removeProperty('--sticky-top');
        root.style.removeProperty('--sticky-bottom');
      });
    });
  }

  /** Chip phạm vi: tính từ me, không chờ số liệu của trang (brief 3a). */
  protected readonly scope = computed(() => {
    const me = this.auth.me();
    const tab = this.dataTab()?.id;
    if (me?.workforceScope !== 'own' || !me.department || (tab !== 'overview' && tab !== 'workforce')) return null;
    return me.department;
  });
}
