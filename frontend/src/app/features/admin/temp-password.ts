import { ChangeDetectionStrategy, Component, ElementRef, afterNextRender, input, signal, viewChild } from '@angular/core';
import { Icon } from '../../shared/icon';

let nextId = 0;

/**
 * Mật khẩu tạm, chỉ hiện một lần (contract mục 5, 6). Nút Sao chép dùng Clipboard API;
 * khi trang chạy qua HTTP nội bộ (không có Clipboard API) thì chọn sẵn chữ và dùng execCommand.
 */
@Component({
  selector: 'app-temp-password',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="pw">
      <label class="pw__label" [for]="id">Mật khẩu tạm của {{ userName() }}</label>
      <div class="pw__row">
        <input #box [id]="id" class="pw__value" translate="no" readonly [value]="password()" autocomplete="off" spellcheck="false"
          (focus)="box.select()" />
        <button #copyBtn type="button" class="btn" (click)="copy()">
          <app-icon [name]="copied() ? 'check' : 'adminCopy'" [size]="16" />{{ copied() ? 'Đã sao chép' : 'Sao chép' }}
        </button>
      </div>
      <p class="pw__status" role="status">{{ status() }}</p>
    </div>
  `,
  styles: `
    .pw { display: grid; gap: 6px; }
    .pw__label { font-size: 13px; font-weight: 600; }
    .pw__row { display: flex; gap: 8px; flex-wrap: wrap; }
    .pw__value {
      flex: 1 1 200px;
      min-width: 0;
      min-height: 44px;
      padding: 0 12px;
      border: 1px solid var(--border-strong);
      border-radius: 8px;
      background: var(--surface-2);
      color: var(--text-1);
      font: 600 18px/1 ui-monospace, 'Cascadia Mono', Consolas, monospace;
      letter-spacing: 0.08em;
    }
    .btn { min-height: 44px; }
    .pw__status { margin: 0; min-height: 20px; font-size: 13px; color: var(--text-2); }
  `,
})
export class TempPassword {
  readonly password = input.required<string>();
  readonly userName = input.required<string>();

  protected readonly id = `temp-pw-${++nextId}`;
  protected readonly copied = signal(false);
  protected readonly status = signal('');
  private readonly box = viewChild.required<ElementRef<HTMLInputElement>>('box');
  private readonly copyBtn = viewChild.required<ElementRef<HTMLButtonElement>>('copyBtn');

  constructor() {
    // Nút vừa bấm (Đặt lại, Tạo) đã biến mất: đưa focus tới nút Sao chép để bàn phím không bị lạc.
    afterNextRender(() => this.copyBtn().nativeElement.focus());
  }

  protected async copy(): Promise<void> {
    let ok = false;
    try {
      if (navigator.clipboard && window.isSecureContext) {
        await navigator.clipboard.writeText(this.password());
        ok = true;
      }
    } catch {
      ok = false;
    }
    if (!ok) {
      const el = this.box().nativeElement;
      el.focus();
      el.select();
      try {
        ok = document.execCommand('copy');
      } catch {
        ok = false;
      }
    }
    this.copied.set(ok);
    this.status.set(ok ? 'Đã sao chép vào bộ nhớ tạm.' : 'Không sao chép tự động được. Chữ đã được chọn sẵn, hãy bấm Ctrl+C.');
  }
}
