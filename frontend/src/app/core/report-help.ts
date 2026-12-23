/**
 * Lời giải thích sau nút ⓘ của từng khối số liệu (contract v1.30), viết theo định nghĩa ở contract mục 20.3, 20.4.
 * Đổi cách tính ở server thì sửa cả ở đây.
 */
const BPH = 'Năng suất là số lượt dỡ, xếp làm được trong một giờ, tính từ lượt đầu tiên đến lượt cuối cùng của mỗi chuyến tàu.';
const UPH = 'Năng suất là số xe làm được trong một giờ, tính từ xe đầu tiên đến xe cuối cùng của mỗi chuyến tàu.';
const COMPARE = 'Cột "Hiện tại" là các tàu đang ở cầu, các cột bình quân tính từ đầu tuần, đầu tháng, đầu quý và đầu năm đến nay. Đường nét đứt là định mức.';
const MONTHLY = 'Cột là số của kỳ đang xem, chia theo ngày hoặc theo tháng. Đường là số đem ra so sánh.';
const PLAN = 'So số làm được với kế hoạch ở từng mốc trên biểu đồ. Kế hoạch nhập theo tháng, khi chỉ tính một phần tháng thì được chia đều theo ngày.';
const SHARE = 'Số phần trăm cho biết chiếm bao nhiêu trong tổng.';

export const REPORT_HELP: Readonly<Record<string, string>> = {
  ov_teu: MONTHLY,
  ov_roro_units: MONTHLY,
  tp_calendar: 'Mỗi ô là một ngày, màu càng đậm thì sản lượng càng nhiều, ô xám là ngày chưa có số. Lịch tính theo ngày làm hàng còn số tháng tính theo kỳ của chuyến tàu, nên cộng các ngày lại có thể lệch đôi chút so với tổng tháng.',
  tp_mix: 'Sản lượng trong kỳ chia theo ba cách: dỡ hay xếp, có hàng hay rỗng, và theo cỡ container. Phần cỡ container đếm theo số cont, hai phần còn lại tính theo TEU.',
  tp_lines: 'Sản lượng của từng hãng tàu trong kỳ.',
  rr_mix: 'Xe RoRo trong kỳ chia theo chiều, tính cả số xe và khối lượng. Nhập là dỡ khỏi tàu, xuất là xếp lên tàu.',
  rr_operators: 'Số xe RoRo của từng hãng tàu trong kỳ.',
  opc_pd_plan: PLAN,
  opr_pd_plan: PLAN,
  opc_pd_lines: `Sản lượng của từng hãng tàu trong kỳ. ${SHARE}`,
  opr_pd_makers: `Số xe của từng hãng xe làm được trong kỳ. Xe không ghi hãng được xếp vào "Chưa rõ". ${SHARE}`,
  opc_pd_productivity: `${BPH} Nhập là dỡ hàng khỏi tàu, xuất là xếp hàng lên tàu. Chuyến mới làm một lượt thì chưa tính.`,
  opc_pd_cy: 'Cho biết container đi qua bãi hay chuyển thẳng giữa tàu và xe, các trường hợp còn lại gộp vào "Khác". Số giữa vòng tròn là tổng số lượt dỡ, xếp.',
  opc_now_occupancy: 'Bãi đang đầy bao nhiêu phần trăm so với sức chứa. Container quá 90 ngày là những cont đã nằm ở bãi hơn ba tháng.',
  opr_now_occupancy: 'Bãi xe đang đầy bao nhiêu phần trăm so với số chỗ đỗ.',
  opc_now_stock_type: 'Container đang nằm trong bãi, chia theo loại hàng.',
  opc_now_stock_line: 'Container đang nằm trong bãi, chia theo hãng tàu.',
  opr_now_stock_maker: 'Xe đang đỗ trong bãi, chia theo hãng xe. Xe không ghi hãng được xếp vào "Chưa rõ".',
  opc_now_compare_bph: `${BPH} ${COMPARE}`,
  opr_now_compare: `${UPH} ${COMPARE}`,
  opc_now_compare_gate: 'Trung bình một xe mất bao lâu từ lúc vào cổng đến lúc ra cổng. Cột "Hiện tại" là các xe đã ra trong ngày. Đường nét đứt là thời gian chuẩn.',
  opc_now_vessels: `Các tàu đang ở cầu và đã bắt đầu làm hàng. Nhập là số cont đã dỡ, xuất là số cont đã xếp. ${BPH}`,
  opr_now_vessels: `Các tàu chở xe đang ở cầu, kèm tổng số xe của chuyến và số xe đã làm xong. ${UPH}`,
  opc_now_trucks: 'Những xe đã vào cổng mà chưa thấy ra. Nếu đã đặt thời gian chuẩn thì chỉ hiện xe ở lâu quá mức đó.',
};
