# 請求路徑與維護索引

```mermaid
flowchart LR
  Browser --> Nginx
  Nginx --> Vue
  Nginx --> Controllers
  Client --> Nginx --> PlaceTools
  Controllers --> Application
  Nginx --> ItineraryTools --> ItineraryService
  PlaceTools --> McpImageService --> PlaceImageService
  PlaceTools --> Application
  Infrastructure --> Application --> Domain
  Infrastructure --> SQLServer
  Infrastructure --> Images
```

## 程式組成

- frontend/src/main.ts 掛載 Pinia 與 Vue Router。App.vue 組合頂欄、分享、帳號選單和錯誤通知。router/index.ts 限制管理路由與首次改密碼。shared/api/http.ts 維護同源 Axios、CSRF 與 ProblemDetails。assets/styles/main.css 定義 Tailwind 主題與響應式版面。
- features/auth 的 authStore 與 LoginView 管理身分及密碼。features/admin 的 adminApi、AdminView 實作帳號啟停、重設、稽核和還原。features/places 的 placeSchema 提供 Zod 與 TypeScript 資料型別，usePlaces 負責分頁、選取與過期請求處理，PlaceListView、PlaceDetail、PlaceEditView、PlaceGallery 組成清單、詳情、表單及相簿，placeApi 管理 If-Match 及資料傳輸。
- Travel.Api/Program.cs 為 DI 入口，註冊 Identity、Cookie、CSRF、限速、ProblemDetails、IAccounts、IPlaces、PlaceService、PlaceImageService、IImageStorage、SQL Server 與 OpenAPI。Authentication/Remote.cs 設定 OpenIddict 授權、驗證與 MCP SDK。OAuthController 處理登入後同意畫面及授權碼交換。代理標頭、例外轉譯、狀態碼回應、速率限制、身分驗證、授權、MCP 專用 Bearer 檢查先於端點執行。
- Travel.Application 定義 IAccounts、IPlaces、IImageStorage 與共用業務。Travel.Domain 僅含 Place、PlaceImage、McpRequest、AuditLog，負責相簿排序等規則。Travel.Infrastructure 提供 ApplicationUser、Accounts、TravelDbContext、PlaceConfiguration、Places 與 LocalImageStorage。Api 引用 Application、Infrastructure，Infrastructure 引用 Application 與 Domain，Application 只引用 Domain。
- deploy/nginx/default.conf 終止 TLS 並代理到同一 Host，deploy/scripts 下 dev-certs、backup、restore 分別負責本機憑證、一致備份和隔離還原。測試各自位於兩端的 tests，編譯版本與各專案參考見 csproj、props、package.json 及 lockfile。

## 網站新增景點

PlaceEditView 將表單轉為可空欄位，驗證後呼叫 placeApi.save。http.ts 先拿 CSRF 再 POST /api/v1/places。Cookie 由 Identity 驗證安全戳，PlacesController.CreateAsync 只傳遞允許輸入。PlaceService.WriteAsync 查核啟用狀態與改密碼要求，合併欄位並執行 PlaceValidator。Places.SaveAsync 在同一個 SQL 交易內先寫 Places、取得 rowversion，再寫 AuditLogs。Controller 回傳 201、ETag 與 PlaceView，路由切換到景點詳情。

## AI 修改景點

用戶端完成 [OAuth](mcp.md)，送出 /mcp tools/call。Program 驗證 Bearer 及帳號，PlaceTools.UpdateAsync 查核 places.write，傳入使用者、ID、expected_version 與 changes。PlaceService 與網站使用同一欄位白名單及驗證器，先比對版本，再由 EF 執行含原版本條件的 UPDATE。成功時稽核來源為 MCP，回傳新版本。過期回傳結構化 412，重新查詢後再決定變更。create_place 額外在交易中寫入 McpRequests。

## 上傳圖片

PlaceGallery 將單一檔案放入 FormData，placeApi.album 附加版本及 CSRF。PlaceImagesController 接收串流。PlaceImageService 查驗帳號與容量，LocalImageStorage 以 SkiaSharp 識別格式及像素，轉為 WebP 存入隨機檔名。PlaceService 再驗權限、版本與張數，加入 metadata，更新封面及排序並以 SQL 交易提交。寫入失敗會嘗試移除新檔。讀取前重新查核景點、瀏覽權與圖片歸屬。

## 每日行程與地圖

首頁 ItineraryView 組合 DayEditor、RouteMap、PeoplePanel 與 PortraitBadge。days.ts 封裝當日行程和順序，companions.ts 管理標題、頭像與邀請。RouteMap 將有效經緯度轉成依時間排序的標記，兩側以選取索引同步。初始為站點連線，使用者要求道路查詢後才送出座標。邀請以 JoinView 接收 fragment，成功後回到登入。ItineraryController → ItineraryService → IDays / Days 寫入日期、明細、稽核。CompanionsController 經 IAccounts 使用 Identity 與 BoardSettings。

## 交付檔案樹

以下列出版本庫中的完整相對路徑，排除生成物、秘密及個人工作區檔案。

~~~text
.agents/skills/git-feature-flow/agents/openai.yaml
.agents/skills/git-feature-flow/SKILL.md
.editorconfig
.env.example
.gitattributes
.gitignore
AGENTS.md
backend/.dockerignore
backend/Directory.Build.props
backend/Directory.Packages.props
backend/Dockerfile
backend/dotnet-tools.json
backend/global.json
backend/src/Travel.Api/appsettings.json
backend/src/Travel.Api/Authentication/OAuthController.cs
backend/src/Travel.Api/Authentication/Remote.cs
backend/src/Travel.Api/Controllers/AuthController.cs
backend/src/Travel.Api/Controllers/CompanionsController.cs
backend/src/Travel.Api/Controllers/ItineraryController.cs
backend/src/Travel.Api/Controllers/PlaceImagesController.cs
backend/src/Travel.Api/Controllers/PlacesController.cs
backend/src/Travel.Api/Mcp/Tools/ItineraryTools.cs
backend/src/Travel.Api/Mcp/Tools/PlaceTools.cs
backend/src/Travel.Api/packages.lock.json
backend/src/Travel.Api/Program.cs
backend/src/Travel.Api/Travel.Api.csproj
backend/src/Travel.Application/Features/Auth/IAccounts.cs
backend/src/Travel.Application/Features/Images/McpImageService.cs
backend/src/Travel.Application/Features/Images/PlaceImageService.cs
backend/src/Travel.Application/Features/Itinerary/ItineraryService.cs
backend/src/Travel.Application/Features/Places/PlaceInput.cs
backend/src/Travel.Application/Features/Places/PlaceService.cs
backend/src/Travel.Application/Interfaces/IImageStorage.cs
backend/src/Travel.Application/Interfaces/IPlaces.cs
backend/src/Travel.Application/packages.lock.json
backend/src/Travel.Application/Travel.Application.csproj
backend/src/Travel.Domain/Entities/AuditLog.cs
backend/src/Travel.Domain/Entities/ItineraryDay.cs
backend/src/Travel.Domain/Entities/McpRequest.cs
backend/src/Travel.Domain/Entities/Place.cs
backend/src/Travel.Domain/Entities/PlaceImage.cs
backend/src/Travel.Domain/packages.lock.json
backend/src/Travel.Domain/Travel.Domain.csproj
backend/src/Travel.Infrastructure/Identity/Accounts.cs
backend/src/Travel.Infrastructure/Identity/ApplicationUser.cs
backend/src/Travel.Infrastructure/Identity/BoardSettings.cs
backend/src/Travel.Infrastructure/packages.lock.json
backend/src/Travel.Infrastructure/Persistence/Configurations/DayConfiguration.cs
backend/src/Travel.Infrastructure/Persistence/Configurations/PlaceConfiguration.cs
backend/src/Travel.Infrastructure/Persistence/Migrations/20261216162433_Initial.cs
backend/src/Travel.Infrastructure/Persistence/Migrations/20261216162433_Initial.Designer.cs
backend/src/Travel.Infrastructure/Persistence/Migrations/20261216170154_DailyRoute.cs
backend/src/Travel.Infrastructure/Persistence/Migrations/20261216170154_DailyRoute.Designer.cs
backend/src/Travel.Infrastructure/Persistence/Migrations/20261216171306_Companions.cs
backend/src/Travel.Infrastructure/Persistence/Migrations/20261216171306_Companions.Designer.cs
backend/src/Travel.Infrastructure/Persistence/Migrations/20261217132713_StopEditor.cs
backend/src/Travel.Infrastructure/Persistence/Migrations/20261217132713_StopEditor.Designer.cs
backend/src/Travel.Infrastructure/Persistence/Migrations/TravelDbContextModelSnapshot.cs
backend/src/Travel.Infrastructure/Persistence/Repositories/Days.cs
backend/src/Travel.Infrastructure/Persistence/Repositories/Places.cs
backend/src/Travel.Infrastructure/Persistence/TravelDbContext.cs
backend/src/Travel.Infrastructure/Storage/CommonsImages.cs
backend/src/Travel.Infrastructure/Storage/LocalImageStorage.cs
backend/src/Travel.Infrastructure/Travel.Infrastructure.csproj
backend/tests/Travel.Api.IntegrationTests/ApiTests.cs
backend/tests/Travel.Api.IntegrationTests/CollaborationTests.cs
backend/tests/Travel.Api.IntegrationTests/CompanionTests.cs
backend/tests/Travel.Api.IntegrationTests/DaysTests.cs
backend/tests/Travel.Api.IntegrationTests/ImagesTests.cs
backend/tests/Travel.Api.IntegrationTests/McpTests.cs
backend/tests/Travel.Api.IntegrationTests/packages.lock.json
backend/tests/Travel.Api.IntegrationTests/PlacesTests.cs
backend/tests/Travel.Api.IntegrationTests/Travel.Api.IntegrationTests.csproj
backend/tests/Travel.Application.Tests/packages.lock.json
backend/tests/Travel.Application.Tests/Travel.Application.Tests.csproj
backend/tests/Travel.Application.Tests/ValidationTests.cs
backend/tests/Travel.Domain.Tests/packages.lock.json
backend/tests/Travel.Domain.Tests/PlaceTests.cs
backend/tests/Travel.Domain.Tests/Travel.Domain.Tests.csproj
backend/Travel.slnx
deploy/nginx/default.conf
deploy/scripts/backup.ps1
deploy/scripts/dev-certs.ps1
deploy/scripts/restore.ps1
docker-compose.yml
docs/api.md
docs/architecture.md
docs/database.md
docs/decisions.md
docs/mcp.md
docs/test-report.md
docs/ui-review/1586.png
docs/ui-review/360.png
docs/ui-review/390.png
frontend/.dockerignore
frontend/.npmrc
frontend/.prettierrc
frontend/Dockerfile
frontend/eslint.config.js
frontend/index.html
frontend/package.json
frontend/package-lock.json
frontend/playwright.config.ts
frontend/src/App.vue
frontend/src/assets/styles/main.css
frontend/src/features/admin/api/adminApi.ts
frontend/src/features/admin/views/AdminView.vue
frontend/src/features/auth/stores/authStore.ts
frontend/src/features/auth/views/LoginView.vue
frontend/src/features/itinerary/api/companions.ts
frontend/src/features/itinerary/api/days.ts
frontend/src/features/itinerary/components/DayEditor.vue
frontend/src/features/itinerary/components/PeoplePanel.vue
frontend/src/features/itinerary/components/PortraitBadge.vue
frontend/src/features/itinerary/components/RouteMap.vue
frontend/src/features/itinerary/itinerary.css
frontend/src/features/itinerary/views/ItineraryView.vue
frontend/src/features/itinerary/views/JoinView.vue
frontend/src/features/places/api/placeApi.ts
frontend/src/features/places/components/PlaceDetail.vue
frontend/src/features/places/components/PlaceGallery.vue
frontend/src/features/places/composables/usePlaces.ts
frontend/src/features/places/schemas/placeSchema.ts
frontend/src/features/places/views/PlaceEditView.vue
frontend/src/features/places/views/PlaceListView.vue
frontend/src/google.d.ts
frontend/src/main.ts
frontend/src/router/index.ts
frontend/src/shared/api/http.ts
frontend/tests/e2e/conflict.spec.ts
frontend/tests/e2e/days.spec.ts
frontend/tests/e2e/maps.spec.ts
frontend/tests/e2e/places.spec.ts
frontend/tests/inspector.mjs
frontend/tests/load.mjs
frontend/tests/seed.mjs
frontend/tests/seedDays.mjs
frontend/tests/unit/schema.test.ts
frontend/tsconfig.json
frontend/vite.config.ts
README.md
~~~

ProfileView.vue 經 authStore、AuthController、IAccounts 修改 Identity 的 DisplayName，不改登入識別、OAuth 主體和歷史別名。

## 多人行程

網站與 MCP 共用 PlanningService。規劃寫入依日期取得 SQL Server 更新鎖，再檢查提案、票、個人選擇或時段版本。票數只計入啟用帳號。票選以定案優先，其餘依票數、建立時間與 ID 排序。原安排並列第一時沿用。個人未指定時採用原安排。地圖和導航採相同站序。頁面每八秒重新讀取當日規劃，背景分頁暫停，編輯對話框保留草稿。

## 住宿與路線

每日旅館由該日所有旅伴共用，公開行程連結也能看到。網站與 MCP 各自用相同規則補齊缺少的出發、返回端點，保留中途回訪。額外端點不占時段、不接受投票、沒有預設時間。只有旅館的日期顯示一個地標。路線比較與估算計入旅館往返里程，沒有時間的路段不判定空檔是否足夠。
