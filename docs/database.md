# SQL Server

```mermaid
erDiagram
 AspNetUsers ||--o{ Places : creates
 AspNetUsers ||--o{ Places : updates
 Places ||--o{ PlaceImages : contains
 AspNetUsers ||..o{ AuditLogs : acts
 AspNetUsers ||..o{ McpRequests : retries
 OpenIddictApplications ||--o{ OpenIddictAuthorizations : authorizes
 OpenIddictAuthorizations ||--o{ OpenIddictTokens : grants
```

TravelDbContext 共用 Identity、OpenIddict 與業務模型。Places.CreatedBy、UpdatedBy 與 PlaceImages.PlaceId 有外鍵。AuditLogs 及 McpRequests 以 GUID 記錄操作者作邏輯關聯。Identity 使用 Guid、IsAdmin、IsActive、MustChangePassword。資料庫不儲存圖片二進位。UTC datetimeoffset，費用 decimal(18,2)。Category、Status、UpdatedAt、稽核時間均有索引。McpRequests 的 ActorId + RequestId 唯一。

所有景點寫入都更新 UpdatedAt。REST 先檢查 If-Match，EF 再以 SQL Server rowversion 條件更新，避免同時通過前置檢查的競爭。先 SaveChanges 取得新版本，再於同一交易寫入稽核快照與重試結果。已軟刪除的景點保持圖片與版本，只有管理員可以還原。圖片本身刪除後不能透過景點還原取回。

DailyRoute migration 新增 Days、ItineraryItems。日期唯一，Days.RowVersion 保護整日替換，Items 依 SortOrder 顯示，外鍵指向景點。Companions migration 增加全站單筆 BoardSettings（含版本）與使用者頭像儲存鍵。未接受邀請的帳號無密碼且不列為有效旅伴。標題與行程變更同步寫入 AuditLogs。

## 遷移與回滾

在 backend 使用 Development 環境和獨立資料庫執行 `dotnet tool restore`。新增遷移使用 `dotnet ef migrations add Name -p src/Travel.Infrastructure -s src/Travel.Api -o Persistence/Migrations`。檢查 `dotnet ef migrations script --idempotent -p src/Travel.Infrastructure -s src/Travel.Api`，備份後再套用。正式服務啟動不會自動更新結構。

回滾先停止舊環境的寫入，切到前一版程式與相符的備份。設定新的 COMPOSE_PROJECT_NAME、未占用的 HTTPS_PORT、同一環境的秘密及證書，先 docker compose build，再執行 `powershell -File deploy/scripts/restore.ps1 -Source D:\TravelBackup\日期`。僅在全新 volumes、相同 SQL Server 資料檔路徑執行，禁止覆寫已有資料庫。核對登入、圖片雜湊、景點數和編輯，確認後才切回流量。備份點之後的寫入需另行復原，保留舊 volumes。
