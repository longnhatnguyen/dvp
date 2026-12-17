import { ChangeDetectionStrategy, Component, ElementRef, input, output, viewChild } from '@angular/core';
import { Icon, IconName } from '../../shared/icon';

export interface MenuItem {
  id: string;
  label: string;
  icon: IconName;
  danger?: boolean;
}

let nextId = 0;
const ITEM_H = 44;
const MENU_W = 232;
/** Ước lượng chiều cao dòng lý do (3 dòng chữ 13px) để chọn mở lên hay xuống. */
const NOTE_H = 72;

/**
 * Menu thao tác của một dòng, dựng bằng Popover API: trình duyệt lo Esc, bấm ra ngoài để đóng và lớp trên cùng
 * (không bị bảng cắt). Mũi tên lên/xuống di chuyển giữa các mục; chọn xong thì focus về nút mở.
 */
@Component({
  selector: 'app-row-menu',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button #btn type="button" class="icon-btn trigger" aria-haspopup="menu" [attr.popovertarget]="id" [attr.aria-label]="label()">
      <app-icon name="adminMore" />
    </button>
    <div #menu [id]="id" popover class="menu" role="menu" [attr.aria-label]="label()"
      [attr.aria-describedby]="note() ? id + '-note' : null" (beforetoggle)="place($event)" (toggle)="toggled($event)" (keydown)="onKey($event)">
      @for (it of items(); track it.id) {
        <button type="button" role="menuitem" class="item" [class.danger]="it.danger" (click)="choose(it.id)">
          <app-icon [name]="it.icon" [size]="16" />{{ it.label }}
        </button>
      }
      @if (note(); as n) { <p class="note" role="none" [id]="id + '-note'">{{ n }}</p> }
    </div>
  `,
  styles: `
    :host { display: inline-flex; }
    .trigger { width: 40px; height: 40px; }
    .menu {
      position: fixed;
      inset: auto;
      margin: 0;
      width: ${MENU_W}px;
      padding: 4px;
      border: 1px solid var(--border-strong);
      border-radius: 10px;
      background: var(--surface);
      color: var(--text-1);
      box-shadow: 0 10px 30px rgba(10, 15, 40, 0.18);
    }
    .item {
      display: flex;
      align-items: center;
      gap: 10px;
      width: 100%;
      min-height: ${ITEM_H}px;
      padding: 0 12px;
      border: 0;
      border-radius: 6px;
      background: transparent;
      text-align: left;
      cursor: pointer;
      &:hover, &:focus-visible { background: var(--surface-2); }
    }
    .danger { color: var(--critical-text); }
    .note { margin: 4px 0 0; padding: 8px 12px 6px; border-top: 1px solid var(--border); font-size: 13px; color: var(--text-2); }
    @media (pointer: coarse) { .trigger { width: 44px; height: 44px; } }
  `,
})
export class RowMenu {
  readonly label = input.required<string>();
  readonly items = input.required<MenuItem[]>();
  /** Một dòng lý do dưới các mục, vd. vì sao thao tác bị ẩn. */
  readonly note = input<string | null>(null);
  readonly select = output<string>();

  protected readonly id = `row-menu-${++nextId}`;
  private readonly btn = viewChild.required<ElementRef<HTMLButtonElement>>('btn');
  private readonly menu = viewChild.required<ElementRef<HTMLElement>>('menu');
  private readonly onScroll = () => this.menu().nativeElement.hidePopover();

  /** Đặt vị trí trước khi hiện, để không nháy ở giữa màn hình. Không đủ chỗ phía dưới thì mở lên trên. */
  protected place(e: Event): void {
    if ((e as Event & { newState?: string }).newState !== 'open') return;
    const r = this.btn().nativeElement.getBoundingClientRect();
    const h = this.items().length * ITEM_H + 10 + (this.note() ? NOTE_H : 0);
    const top = r.bottom + 4 + h > window.innerHeight - 8 ? Math.max(8, r.top - h - 4) : r.bottom + 4;
    const left = Math.min(Math.max(8, r.right - MENU_W), window.innerWidth - MENU_W - 8);
    const s = this.menu().nativeElement.style;
    s.top = `${top}px`;
    s.left = `${left}px`;
  }

  protected toggled(e: Event): void {
    if ((e as Event & { newState?: string }).newState === 'open') {
      this.buttons()[0]?.focus();
      window.addEventListener('scroll', this.onScroll, { capture: true, once: true });
      window.addEventListener('resize', this.onScroll, { once: true });
    } else {
      window.removeEventListener('scroll', this.onScroll, { capture: true });
      window.removeEventListener('resize', this.onScroll);
    }
  }

  protected onKey(e: KeyboardEvent): void {
    const list = this.buttons();
    const i = list.indexOf(document.activeElement as HTMLButtonElement);
    let next = -1;
    if (e.key === 'ArrowDown') next = (i + 1) % list.length;
    else if (e.key === 'ArrowUp') next = (i - 1 + list.length) % list.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = list.length - 1;
    else if (e.key === 'Tab') this.menu().nativeElement.hidePopover();
    if (next >= 0) {
      e.preventDefault();
      list[next].focus();
    }
  }

  protected choose(id: string): void {
    this.menu().nativeElement.hidePopover();
    this.btn().nativeElement.focus();
    this.select.emit(id);
  }

  private buttons(): HTMLButtonElement[] {
    return Array.from(this.menu().nativeElement.querySelectorAll<HTMLButtonElement>('[role="menuitem"]'));
  }
}
