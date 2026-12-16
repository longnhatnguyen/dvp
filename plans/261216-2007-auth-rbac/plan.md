# Plan: Đăng nhập, tài khoản, phân quyền (dashboard BGĐ Cảng Đình Vũ)

- **Đầu vào:** [brainstorm-261216-auth-rbac.md](../reports/brainstorm-261216-auth-rbac.md).
- **Contract:** [contract.md](contract.md). CR7 là chủ.
- **Triage:** Lớn. Khoảng 30 file, 2.500–3.000 dòng, thêm DB, đổi API contract.
- **Duyệt:** user duyệt ngày 2026-12-16 và chọn giữ .NET 9.

## Phân công
| Phạm vi | Lead | Phụ thuộc | Quyết định | Bằng chứng |
|---|---|---|---|---|
| Sửa lỗi review commit 006d92b | CR7, làm trên cây chính | Có kết quả cả hai review | CR7 | Build, tái hiện lại lỗi, VAN_DIJK soát diff |
| Backend auth | MODRIC, worktree | Commit phase 1, contract | CR7 (contract) | `dotnet test` có ma trận quyền, build 0 warning |
| Frontend auth | NEYMAR, worktree | Commit phase 1, contract | CR7 (contract) | `ng build` 0 warning, ảnh chụp theo fixture |
| Tích hợp, e2e, review | CR7 | Phase 2 và 3 | CR7 | E2E từng tài khoản, ảnh chụp, VAN_DIJK và review đối kháng |

Lead làm đúng contract. Thấy contract sai hoặc thiếu thì báo CR7, không tự đổi.

Phase 2 và 3 chạy song song trong worktree riêng. Lý do: app trên localhost:4200 và :5051 vẫn đang chạy cho user xem, không được để code dở dang làm hỏng nó.

## Phases
| # | Phase | Trạng thái |
|---|---|---|
| 1 | [Sửa lỗi review commit 006d92b](phase-01-review-fixes.md) | in progress |
| 2 | [Backend: Identity, đăng nhập, chặn quyền, lọc phòng, nhật ký, test](phase-02-backend.md) | pending |
| 3 | [Frontend: đăng nhập, khung, guard, quản trị](phase-03-frontend.md) | pending |
| 4 | [Tích hợp, e2e, review, tài liệu, push](phase-04-verify.md) | pending |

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
2. **Backend và frontend làm song song nên lệch contract**, tới lúc tích hợp thì vỡ.
   - Chặn bằng contract chi tiết; Lead không được tự đổi contract.
   - Phase 4 chạy e2e bằng tài khoản thật.
3. **Ma trận quyền mẫu chưa qua BGĐ.** Ma trận chỉnh được trên giao diện, nên nếu sai thì chỉnh lại, không phải sửa code.
