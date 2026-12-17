import { ChangeDetectionStrategy, Component, ElementRef, afterNextRender, input, output, viewChild } from '@angular/core';
import { Icon } from '../../shared/icon';

let nextId = 0;

/**
 * Khung dialog dùng `<dialog>.showModal()`: trình duyệt lo bẫy focus, nền mờ, phím Esc, và trả focus về nút đã mở
 * khi đóng. Component mở ngay khi được tạo; cha bỏ nó khỏi DOM khi nhận `closed`.
 * Khi `busy` (đang gửi yêu cầu) thì không cho đóng, để không mất kết quả như mật khẩu tạm.
 * Đặt `autofocus` lên phần tử cần focus đầu tiên (nút Huỷ với thao tác nguy hiểm, ô đầu tiên với form).
 */
@Component({
  selector: 'app-admin-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog #dlg [class.wide]="wide()" [attr.aria-labelledby]="id" (cancel)="onCancel($event)" (close)="closed.emit()">
      <header class="head">
        <h2 [id]="id">{{ heading() }}</h2>
        <button type="button" class="icon-btn" (click)="close()" [disabled]="busy()" aria-label="Đóng">
          <app-icon name="close" />
        </button>
      </header>
      <div class="body"><ng-content /></div>
      <footer class="foot"><ng-content select="[actions]" /></footer>
    </dialog>
  `,
  styles: `
    dialog {
      width: min(560px, calc(100vw - 24px));
      max-height: calc(100dvh - 24px);
      padding: 0;
      overflow: hidden; /* Chỉ phần thân cuộn: không lồng hai thanh cuộn. */
      border: 1px solid var(--border);
      border-radius: var(--radius);
      background: var(--surface);
      color: var(--text-1);
      box-shadow: 0 20px 50px rgba(10, 15, 40, 0.25);
    }
    dialog[open] { display: flex; flex-direction: column; }
    dialog.wide { width: min(880px, calc(100vw - 24px)); }
    dialog::backdrop { background: rgba(10, 12, 25, 0.5); }
    .head { display: flex; align-items: center; justify-content: space-between; gap: 12px; padding: 14px 16px 14px 20px; border-bottom: 1px solid var(--border); }
    h2 { margin: 0; font-size: 17px; font-weight: 650; }
    .body { flex: 1 1 auto; min-height: 0; padding: 20px; overflow: auto; overscroll-behavior: contain; }
    .foot { display: flex; flex-wrap: wrap-reverse; justify-content: flex-end; gap: 12px; padding: 12px 20px; border-top: 1px solid var(--border); }
    .foot:empty { display: none; }
    /* Nút nằm trong <div actions> chiếu vào: cho div "trong suốt" để gap của .foot áp lên từng nút. */
    .foot ::ng-deep > [actions] { display: contents; }
    @media (pointer: coarse) { .icon-btn { width: 44px; height: 44px; } }
  `,
})
export class AdminDialog {
  readonly heading = input.required<string>();
  readonly busy = input(false);
  readonly wide = input(false);
  readonly closed = output<void>();

  protected readonly id = `admin-dlg-${++nextId}`;
  private readonly dlg = viewChild.required<ElementRef<HTMLDialogElement>>('dlg');

  constructor() {
    afterNextRender(() => {
      const d = this.dlg().nativeElement;
      if (!d.open) d.showModal();
    });
  }

  close(): void {
    if (!this.busy()) this.dlg().nativeElement.close();
  }

  protected onCancel(e: Event): void {
    if (this.busy()) e.preventDefault();
  }
}
