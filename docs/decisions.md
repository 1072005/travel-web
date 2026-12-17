# 技術決策

- .NET SDK 10.0.405、EF Core SQL Server / Identity / OpenAPI 10.0.16，Directory.Packages.props 集中管理，packages.lock.json 固定遞移相依性。Microsoft.Bcl.Cryptography 額外固定 10.0.16 解決還原警告。FluentValidation 12.2.0 處理共用規則。SkiaSharp 3.119.4 與 NativeAssets.Linux.NoDependencies 在 Windows 與 Linux 解碼及 WebP 重編碼。相片不保留原始 EXIF，未導入雲端儲存。
- Vue 3.5.47、Pinia 4.1.1、Vue Router 4.6.5、Axios 1.22.0、Tailwind 4.3.5、Zod 4.6.7、TypeScript 5.9.3、Vite 7.3.8。@lucide/vue 提供圖示。Vitest、Playwright、ESLint 與 Prettier 用於品質檢查。Node 22.18.0、npm 唯一鎖檔。此環境 npm 解析 peer dependency 時出現 edgesOut 錯誤，故專案設定 legacy-peer-deps，已用 Docker npm ci 驗證安裝。Inspector 獨立安裝避免影響前端工具。
- 採單一景點庫，無旅程層。Identity 採 IsAdmin 欄位，登入後顯示編輯者匿名代號，完整帳號及歷史只開放管理員。使用 OpenIddict 7.10.1 發行授權碼，C# MCP SDK 2.4.1 共用 PlaceService。開發使用短期金鑰，重啟需重新授權。
- 依功能合併小型檔案，登入／改密碼、清單／詳情、新增／編輯、管理員兩頁各自共用 View。Router guard 內嵌於 router/index.ts。App.vue 負責頂欄，API 統一經 shared/api/http.ts。使用單一嚴格 tsconfig，沒有未使用的空殼檔。後端 DI 在 Program.cs、Remote.cs。
- 使用者更新驗收要求後，首頁改為每日行程與互動地圖，另保留原本的 /places。旅程名稱屬單一共用看板。邀請使用 Identity 一次性重設流程，沒有多旅程。Leaflet 1.9.4 在未設定 Google 瀏覽器金鑰時提供開放底圖與編號連線。幣別使用 .NET RegionInfo 的現行地區代碼集合，特殊 ISO 單位未完整涵蓋。
- Docker Compose 為本機驗證基準。SQL Developer 與 sa 限開發測試，正式環境需授權、專用帳號及秘密管理。Nginx 和 SQL Server 使用發行通道標籤，正式部署前應記錄並固定已審查的映像 digest。尚未設定正式網站、外部 OAuth 用戶端或主機每日排程。
