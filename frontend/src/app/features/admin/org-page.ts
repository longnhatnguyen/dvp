import { HttpResourceRef } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../../shared/icon';
import { AdminApi, OrgKind, loadError } from './admin-api';
import { OrgItem } from './admin.models';
import { OrgForm } from './org-form';

interface Section {
  kind: OrgKind;
  title: string;
  noun: string;
  res: HttpResourceRef<OrgItem[] | undefined>;
}

/** Phòng ban và chức vụ (contract v1.16 mục 18.3, 18.4): hai bảng trên một màn. Cần quyền admin:org. */
@Component({
  selector: 'app-admin-org-page',
  imports: [Icon, OrgForm, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './org-page.html',
  styleUrls: ['./admin-shared.scss', './org-page.scss'],
})
export class AdminOrgPage {
  private readonly api = inject(AdminApi);

  // GET trả đủ 4 trường từ v1.16; kiểu Department để `active`, `userCount` tuỳ chọn cho API cũ, ở đây ép về OrgItem.
  private readonly departments = this.api.departmentsResource() as HttpResourceRef<OrgItem[] | undefined>;
  private readonly positions = this.api.positionsResource() as HttpResourceRef<OrgItem[] | undefined>;
  protected readonly sections: Section[] = [
    { kind: 'departments', title: 'Phòng ban', noun: 'phòng ban', res: this.departments },
    { kind: 'positions', title: 'Chức vụ', noun: 'chức vụ', res: this.positions },
  ];

  protected readonly dialog = signal<{ kind: OrgKind; item: OrgItem | null } | null>(null);
  protected readonly notice = signal('');

  protected readonly busy = computed(() => this.departments.isLoading() || this.positions.isLoading());

  protected list(s: Section): OrgItem[] {
    return s.res.hasValue() ? s.res.value() : [];
  }

  protected failure(s: Section) {
    const e = s.res.error();
    return e ? loadError(e) : null;
  }

  protected countActive(s: Section): string {
    const all = this.list(s);
    const off = all.filter(i => i.active === false).length;
    return off ? `${all.length - off} đang dùng · ${off} ngừng dùng` : `${all.length} đang dùng`;
  }

  protected sectionOf(kind: OrgKind): Section {
    return this.sections.find(s => s.kind === kind)!;
  }

  protected open(kind: OrgKind, item: OrgItem | null): void {
    this.notice.set('');
    this.dialog.set({ kind, item });
  }

  protected onSaved(kind: OrgKind, e: { item: OrgItem; created: boolean }): void {
    const s = this.sectionOf(kind);
    this.dialog.set(null);
    s.res.reload();
    this.notice.set(e.created ? `Đã thêm ${s.noun} ${e.item.name}.` : `Đã lưu ${s.noun} ${e.item.name}.`);
  }
}
