# 漫遊 · Travel Together

共用景點與相簿，繁體中文介面。訪客預設唯讀，停用公開瀏覽可設 PRIVATE=true。管理員建立帳號，登入後可共同編輯。首頁提供每日行程、時間排序、編號地圖與開車路線。/places 保留原本的共用景點與相簿。點選行程列可在右側定位，點地標可反查左側行程。點「…」查看景點。手機以導覽抽屜切換日期，點「返回行程」回清單。

## 行程與旅伴

- 登入後可建立日期、編輯每日標題、加入現有景點或建立新景點，設定起訖與交通備註。時間按開始時間排序。上下箭頭交換兩個時段內的景點及備註。刪除一天或一站不會刪除景點。頂欄鉛筆編輯整體名稱。
- 各站請填座標。地圖依行程顯示站序連線，點「開車路線」才會送出座標並計算道路距離。無座標站點會被標示並略過。Google Maps 連結可用地址開啟導航，外部服務可能限制途經點數。
- 預設 Leaflet + OpenStreetMap。路線查詢使用 OSRM 示範服務，僅適合低頻展示。公開部署前請依供應商政策設定可用服務。若需原生 Google 地圖，設定 .env 中 GOOGLE_MAPS_BROWSER_KEY，於 Google Cloud 啟用 Maps JavaScript API、Routes API，限制來源網域與可用 API，再重建 api 容器並重啟 Nginx。這是公開瀏覽器金鑰，不可填伺服器秘密。ITINERARY_TITLE 設定尚未存檔前的預設標題。
- 僅管理員可產生一次性邀請。連結接受後生效，未授權訪客只可瀏覽。分享按鈕只複製網址。旅伴可上傳公開頭像，完整帳號清單僅管理員可查。首頁只顯示實際儲存過變更的編輯者，左欄保留摘要、旅伴及每日行程。
- 新資料庫不會自動產生行程。僅在空白本機測試站台依序執行 frontend 下的 `node tests/seed.mjs`、`node tests/seedDays.mjs`，使用 TEST_URL（https://localhost:5178 或本機 Compose 網址）、BootstrapPassword 及 DESIGN_FILE（設計稿絕對路徑）。僅在從未有真人操作的示範庫，可將 DEMO_DATA_THROUGH 設為匯入最後一筆 AuditLogs.CreatedAt 的 ISO 時間。早於或等於該時間的紀錄保留在資料庫，但不列入編輯者及歷史頁。一般環境請留空。示例座標為近似位置，請在實際出遊前核對。地圖與行程 E2E 使用此前置資料。

[桌面預覽](docs/ui-review/1586.png) · [手機預覽](docs/ui-review/360.png) · [架構](docs/architecture.md) · [API](docs/api.md) · [資料庫](docs/database.md) · [MCP](docs/mcp.md) · [決策](docs/decisions.md) · [驗收](docs/test-report.md)

## 本機第一次啟動

需要 Docker Compose v2、Linux x64 容器、PowerShell 與 OpenSSL（Windows 可用 Git for Windows）。SQL Server 映像需接受 Microsoft 授權條款。預設使用 Developer 版，僅限開發及測試。從專案根目錄執行。以下命令適用於新的本機測試環境，已有 .env 或憑證時請沿用。

```powershell
function New-TravelSecret { 'Az7!' + [guid]::NewGuid().ToString('N') }
if (Test-Path .env) { throw '已有設定，請沿用' }
(Get-Content .env.example -Raw).Replace('SQL_PASSWORD=',"SQL_PASSWORD=$(New-TravelSecret)").Replace('BOOTSTRAP_PASSWORD=',"BOOTSTRAP_PASSWORD=$(New-TravelSecret)").Replace('CERT_PASSWORD=',"CERT_PASSWORD=$(New-TravelSecret)") | Set-Content .env -Encoding ascii
powershell -ExecutionPolicy Bypass -File deploy/scripts/dev-certs.ps1
docker compose config -q
docker compose build
docker compose up -d --wait sqlserver
docker compose run --rm api --migrate
docker compose run --rm api --register-client
docker compose up -d --wait
```

開啟 [本機網站](https://localhost:8443)，開發憑證為 30 天自簽 localhost 憑證。登入帳號 admin，初始密碼為本機 .env 的 BOOTSTRAP_PASSWORD，首次啟動空資料庫時才建立。登入後請修改密碼並清空該設定。一般帳號第一次登入或重設後會要求改密碼。設定只存於本機，請勿交付 .env、資料庫備份或金鑰。關閉請用 `docker compose stop`，重新啟動使用 `docker compose up -d --wait`。若更換目錄或 project name，請沿用同一組 volumes 與 COMPOSE_PROJECT_NAME。

## 開發

後端使用 backend/global.json 指定的 .NET SDK 10.0.405，執行時需 SQL Server 2022。開發模式提供 /openapi/v1.json。先設定環境變數 ConnectionStrings__Travel（專用測試資料庫的 SQL Server 連線字串）及 BootstrapPassword（符合大小寫、數字、符號、至少 10 字元的測試密碼）。整合測試及 E2E 都會寫入，禁止指向正式資料庫。每次測試請使用相同的測試管理員密碼。

```powershell
cd backend
$env:ASPNETCORE_ENVIRONMENT='Development'
dotnet tool restore
dotnet restore --locked-mode
dotnet build
dotnet ef database update -p src/Travel.Infrastructure -s src/Travel.Api
dotnet test
dotnet run --project src/Travel.Api --urls https://localhost:7443
```

另一個終端機使用 Node 22.18.0、npm、Chrome。Vite 只代理本機開發 API。Secure Cookie 需 HTTPS，瀏覽器應信任本機開發憑證。測試啟動前設定相同 BootstrapPassword。若要測 Compose，將 TEST_URL 設為 https://localhost:8443 並使用該環境測試密碼。

```powershell
cd frontend
npm ci
npm run lint
npm run typecheck
npm run build
npm test
$env:DEV_CERT="$env:TEMP/travel-dev.pfx"
$env:DEV_PASSWORD=[guid]::NewGuid().ToString()
dotnet dev-certs https -ep $env:DEV_CERT -p $env:DEV_PASSWORD
npm run dev -- --port 5178 --strictPort
```

第三個終端機於 frontend 執行 `npm run test:e2e`。可選 `npm run seed` 僅寫入 localhost 開發站台 的開發資料，執行前設定測試管理員 BootstrapPassword。若有原始設計圖可設定 DESIGN_FILE 為 final.png 絕對路徑，使用其中的示例照片建立測試相簿。每次執行會新增七筆，請勿重複匯入。效能抽測使用 `node tests/load.mjs`，預設連線本機 8443。

## 部署與維運

- 正式部署前更換 SQL 授權與連線、Bootstrap 秘密、金鑰和憑證。將受信任站台憑證與私鑰掛載至 deploy/tls/fullchain.pem、privkey.pem。另在 deploy/certs 放置兩張各自有私鑰的 RSA signing.pfx、encryption.pfx，密碼由 CERT_PASSWORD 提供，容器 app 使用者須能讀取。保護 keys、images 與 db volumes。不要使用測試憑證或開發 SA 連線對外服務。
- ISSUER 須符合使用者端 HTTPS 網址（含非標準 port）。設定 HTTPS_PORT、BIND_ADDRESS 與防火牆。僅 Nginx 允許外部連入。Proxy 僅在隔離網段使用，轉送標頭由 Nginx 覆寫。正式環境建議以秘密管理服務覆寫 API 的 ConnectionStrings__Travel，使用限制權限的應用程式帳號，遷移另由部署帳號執行。
- 每次發版先備份，再建置、審查 migration 並單次執行 --migrate，最後啟動服務。變更 OAuth 用戶端後重跑 --register-client。確認 /health 及 `docker compose ps`，查看 `docker compose logs api frontend`。不要在日誌記錄密碼、授權標頭或請求內容。
- 在排程器設定每日離峰以專案根目錄為工作目錄執行 `powershell -File deploy/scripts/backup.ps1 -Destination ("D:\TravelBackup\" + (Get-Date -Format yyyyMMdd-HHmmss))`（排程可用 PowerShell -Command 表達式）。短暫停止 API，取得一致的 SQL 備份與照片，驗證後恢復 API。另加密異地保存設定及金鑰。定期執行 `docker compose run --rm api --clean-images` 清理超過一天的無主檔案。
- 還原或回滾請參閱 [資料庫操作](docs/database.md)。
