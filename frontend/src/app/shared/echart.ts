import { DestroyRef, Directive, ElementRef, afterNextRender, effect, inject, input, untracked } from '@angular/core';
import { BarChart, HeatmapChart, LineChart, PieChart } from 'echarts/charts';
import {
  CalendarComponent,
  TitleComponent,
  GridComponent,
  LegendComponent,
  MarkAreaComponent,
  MarkLineComponent,
  TooltipComponent,
  VisualMapComponent,
} from 'echarts/components';
import * as echarts from 'echarts/core';
import { SVGRenderer } from 'echarts/renderers';
import { PRINT_DONE_EVENT, PRINT_MEASURE_CLASS } from './print';

// Chỉ nạp phần ECharts thực sự dùng → bundle nhỏ.
echarts.use([
  BarChart, LineChart, HeatmapChart, PieChart,
  GridComponent, TooltipComponent, LegendComponent, MarkAreaComponent, MarkLineComponent, CalendarComponent, VisualMapComponent, TitleComponent,
  SVGRenderer,
]);

export type ChartOption = echarts.EChartsCoreOption;

/** Bọc ECharts: khởi tạo sau khi render, tự co giãn theo khung, cập nhật khi option đổi, huỷ khi rời màn hình. */
@Directive({ selector: '[appEchart]' })
export class Echart {
  readonly option = input.required<ChartOption>({ alias: 'appEchart' });

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private chart?: echarts.ECharts;

  constructor() {
    const destroyRef = inject(DestroyRef);
    let observer: ResizeObserver | undefined;

    afterNextRender(() => {
      this.chart = echarts.init(this.host.nativeElement, null, { renderer: 'svg' });
      this.chart.setOption(untracked(this.option), { notMerge: true });
      observer = new ResizeObserver(() => this.chart?.resize());
      observer.observe(this.host.nativeElement);
    });

    effect(() => {
      const option = this.option();
      this.chart?.setOption(option, { notMerge: true });
    });

    // In (contract 17.4): vẽ lại theo bề rộng khung in trước khi in, trả lại sau.
    const before = () => this.fitPrint();
    const after = () => this.unfitPrint();
    addEventListener('beforeprint', before);
    addEventListener('afterprint', after);
    addEventListener(PRINT_DONE_EVENT, after);

    destroyRef.onDestroy(() => {
      removeEventListener('beforeprint', before);
      removeEventListener('afterprint', after);
      removeEventListener(PRINT_DONE_EVENT, after);
      observer?.disconnect();
      this.chart?.dispose();
    });
  }

  /**
   * Bật tạm lớp đo bố cục in trên `<html>` (cùng luật CSS với `@media print`, khổ A4 ngang), đọc kích thước khung
   * rồi vẽ lại đúng cỡ đó, gỡ lớp trong cùng một lượt nên màn hình không nháy. Thêm viewBox để SVG co theo khung nếu
   * trình duyệt chia trang lệch vài px, thay vì bị cắt.
   */
  private fitPrint(): void {
    const chart = this.chart;
    if (!chart) return;
    const el = this.host.nativeElement;
    const root = el.ownerDocument.documentElement;
    root.classList.add(PRINT_MEASURE_CLASS);
    const width = el.clientWidth, height = el.clientHeight;
    if (width > 0 && height > 0) chart.resize({ width, height });
    root.classList.remove(PRINT_MEASURE_CLASS);
    if (width > 0 && height > 0) el.querySelector('svg')?.setAttribute('viewBox', `0 0 ${width} ${height}`);
  }

  private unfitPrint(): void {
    this.host.nativeElement.querySelector('svg')?.removeAttribute('viewBox');
    // Phải ghi 'auto': ECharts nhớ cỡ đã đặt khi in, `resize()` trống sẽ giữ nguyên bề rộng khổ giấy.
    this.chart?.resize({ width: 'auto', height: 'auto' });
  }
}
