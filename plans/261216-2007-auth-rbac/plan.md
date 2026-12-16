# Plan: Đăng nhập, tài khoản, phân quyền (dashboard BGĐ Cảng Đình Vũ)

> **Tạm dừng tối 16/12/2026.** Trạng thái và việc tiếp theo: [HANDOFF.md](HANDOFF.md).

- **Đầu vào:** [brainstorm-261216-auth-rbac.md](../reports/brainstorm-261216-auth-rbac.md).
- **Contract:** [contract.md](contract.md), v1.1 từ 16/12 (bổ sung sau báo cáo UX). CR7 là chủ.
- **UX:** [báo cáo nghiên cứu](../reports/ux-research-261216-executive-dashboard.md). User yêu cầu thêm ngày 16/12: "tinh hoa, dễ sử dụng, trực quan; không màu mè, thông minh".
- **Triage:** Lớn. Khoảng 30 file, 2.500–3.000 dòng, thêm DB, đổi API contract.
- **Duyệt:** user duyệt ngày 2026-12-16 và chọn giữ .NET 9.

## Phân công
| Phạm vi | Lead | Phụ thuộc | Quyết định | Bằng chứng |
|---|---|---|---|---|
| Sửa lỗi review commit 006d92b | CR7, làm trên cây chính | Có kết quả cả hai review | CR7 | Build, tái hiện lại lỗi, VAN_DIJK soát diff |
| Backend auth | MODRIC, worktree | Commit phase 1, contract | CR7 (contract) | Build 0 warning, chạy thử ở :5061 |
| Test backend (tách từ phase 2 ngày 16/12 để chạy song song) | KANTÉ, worktree, merge nhánh MODRIC | Contract, mục "Test bắt buộc" của phase 2 | CR7 (contract) | `dotnet test`: 13 kịch bản bắt buộc và các kịch bản v1.1 |
| Frontend auth, khung (3a) | NEYMAR-A, worktree | Commit tài liệu v1.1, contract | CR7 (contract) | `ng build` 0 warning, ảnh chụp theo fixture |
| Frontend trang quản trị (3c, tách từ 3a ngày 16/12) | NEYMAR-C, worktree | Commit tài liệu v1.1, contract mục 4, 6, 7, 9 | CR7 (contract) | `ng build` 0 warning, spec `visibility.ts`, ảnh chụp theo fixture |
| Frontend tinh chỉnh UX màn số liệu (3b) | NEYMAR-B, worktree | Commit tài liệu v1.1, báo cáo UX | CR7 (contract, ưu tiên UX) | `ng build` 0 warning, spec hàm thuần, Playwright theo nghiệm thu từng mục |
| Tích hợp, e2e, review | CR7 | Phase 2, 3a, 3b | CR7 | E2E từng tài khoản, ảnh chụp, VAN_DIJK và review đối kháng |

Lead làm đúng contract. Thấy contract sai hoặc thiếu thì báo CR7, không tự đổi.

Phase 2, 3a và 3b chạy song song trong worktree riêng. 3a và 3b sửa hai bộ file tách rời (bảng "Sở hữu file" trong phase 3a); `icon.ts` và `styles.scss` chỉ thêm, dưới dòng đánh dấu của từng bên. Lý do: app trên localhost:4200 và :5051 vẫn đang chạy cho user xem, không được để code dở dang làm hỏng nó.

## Phases
| # | Phase | Trạng thái |
|---|---|---|
| 1 | [Sửa lỗi review commit 006d92b](phase-01-review-fixes.md) | done (`3fb93c9`, VAN_DIJK không còn Critical) |
| 2 | [Backend: Identity, đăng nhập, chặn quyền, lọc phòng, nhật ký, test](phase-02-backend.md) | code xong (`3dd65ec`), 112 test xanh; chờ soát lại vòng cuối |
| 3a | [Frontend: đăng nhập, khung, guard, quản trị](phase-03-frontend.md) | code xong (`ca426e9`); chờ soát lại |
| 3b | [Frontend: tinh chỉnh UX các màn số liệu](phase-03b-ux-refine.md) | code xong (`4dcb2de`); chờ soát lại |
| 3c | Frontend: 3 trang quản trị, gồm P0-9, P1-8, P1-9, P1-10 của [phase 3a](phase-03-frontend.md). CR7 nối route khi gộp. | code xong (`7dd4177`); chưa soát |
| 4 | [Tích hợp, e2e, review, tài liệu, push](phase-04-verify.md) | in progress: đã gộp ở nhánh `feature/auth-rbac-ux`; còn review, e2e 6 tài khoản, README |

**Điểm dừng để user xem (16/12).** User muốn xem giao diện trước khi quyết tiếp:
- Ban đầu 3a và 3b dừng sau nhóm P0 để user xem. Cùng ngày user bỏ điểm dừng: làm liên tục cả P0 lẫn P1, không cần user quyết; chưa push cho tới khi user bảo.
- Bản xem thử chạy ở http://localhost:4201, từ worktree `preview`, tự fast-forward theo nhánh 3b và nối với API cũ :5051. Khi backend và 3a có commit chạy được, CR7 gộp thành bản xem thử có đăng nhập.

## Gates
- Build backend và frontend 0 warning. `dotnet test` xanh.
- Bắt buộc có review của VAN_DIJK và review đối kháng, vì thay đổi chạm vào auth.
- Còn lỗi Critical thì sửa, tối đa 2 vòng, sau đó báo user.
- Commit theo Conventional Commits, tiếng Việt có dấu, không có trailer.

## Nếu plan này sai, khả năng cao nhất là ở đâu?
1. **Lọc theo phòng bị rò.** Báo cáo nào đọc lương thẳng từ nguồn, không qua accessor có phạm vi, sẽ lộ số của phòng khác.
   - Chặn bằng một điểm lọc duy nhất.
   - Chứng minh bằng grep.
   - Test serialize response rồi tìm tên các phòng khác.
2. **Ba nhánh làm song song nên lệch contract hoặc giẫm file của nhau**, tới lúc tích hợp thì vỡ.
   - Chặn bằng contract chi tiết; Lead không được tự đổi contract.
   - 3a và 3b có bảng sở hữu file và "Giao diện giữa 3a và 3b"; CR7 kiểm `git diff --stat` từng nhánh trước khi gộp.
   - Phase 4 chạy e2e bằng tài khoản thật.
3. **Ma trận quyền mẫu chưa qua BGĐ.** Ma trận chỉnh được trên giao diện, nên nếu sai thì chỉnh lại, không phải sửa code.
