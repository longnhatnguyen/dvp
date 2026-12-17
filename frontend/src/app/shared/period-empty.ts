import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from './icon';

/**
 * Kỳ chưa có số (API trả 200 rỗng, không còn 400): một khối gọn thay cho lưới ô "—" hay các thẻ trống.
 * `whole`: cả trang không có số; không thì chỉ thay hàng chỉ số chính, các biểu đồ theo tháng vẫn hiện bên dưới.
 */
@Component({
  selector: 'app-period-empty',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card period-empty" [class.period-empty--whole]="whole()" role="status">
      <app-icon name="info" [size]="20" />
      <div>
        <b>Chưa có số liệu cho {{ periodLabel() }}</b>
        <p>
          @if (whole()) {
            Kỳ này chưa phát sinh số hoặc chưa được đồng bộ. Chọn kỳ khác trên thanh lọc.
          } @else {
            Các chỉ số chính của kỳ này chưa có số. Biểu đồ theo tháng bên dưới vẫn hiện các tháng đã có.
          }
        </p>
      </div>
    </section>
  `,
  styles: `
    .period-empty { display: flex; gap: 12px; align-items: flex-start; color: var(--text-3); }
    .period-empty--whole { padding: 32px 20px; }
    b { color: var(--text-1); font-weight: 600; }
    p { margin: 2px 0 0; font-size: 14px; color: var(--text-2); }
  `,
})
export class PeriodEmpty {
  readonly periodLabel = input.required<string>();
  readonly whole = input(false);
}
