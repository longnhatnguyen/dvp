import { DestroyRef, Directive, ElementRef, afterNextRender, effect, inject, input, untracked } from '@angular/core';
import { BarChart, HeatmapChart, LineChart } from 'echarts/charts';
import {
  CalendarComponent,
  GridComponent,
  LegendComponent,
  MarkAreaComponent,
  MarkLineComponent,
  TooltipComponent,
  VisualMapComponent,
} from 'echarts/components';
import * as echarts from 'echarts/core';
import { SVGRenderer } from 'echarts/renderers';

// Chỉ nạp phần ECharts thực sự dùng → bundle nhỏ.
echarts.use([
  BarChart, LineChart, HeatmapChart,
  GridComponent, TooltipComponent, LegendComponent, MarkAreaComponent, MarkLineComponent, CalendarComponent, VisualMapComponent,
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

    destroyRef.onDestroy(() => {
      observer?.disconnect();
      this.chart?.dispose();
    });
  }
}
