# 每日行程與地圖追加驗收

以五天測試資料驗證。每日站數 7、2、2、2、2。首日 07:00–08:00、08:30–09:30、11:00–12:30、13:00–14:00、15:00–18:00、19:00–20:00、21:00–22:00。另四天標題、站點與費用均為可修改示例。

- 後端 9 項通過，包含 SQL Server 整日重排、過期版本、移除及一次性邀請與重複使用拒絕。
- 前端 lint、型別、建置、Vitest 通過。Playwright 9 項通過，涵蓋原本的衝突與相簿操作、新增的時間儲存、順位切換、重整和三種寬度逐站點擊。
- 獨立驗收修正手機首次顯示地圖縮放、資訊卡覆蓋、地標重疊與透明容器攔截點擊。Docker 版 360、390、1586 寬共 21 次圖釘選擇通過，開車路線回傳 21.4 km。
- 可比對 [桌面](ui-review/1586.png)、[手機清單](ui-review/390.png)、[手機地圖](ui-review/360.png)。示例照片來自需求方設計稿。底圖採 OpenStreetMap，地標依示例座標排列，不直接貼入靜態地圖。真實 Google API 憑證及原生路線服務尚未驗證。

# P0 歷史驗收紀錄

2026-12-17，Windows、Docker Desktop Linux、SQL Server 2022 Developer、.NET SDK 10.0.405、Node 22.18.0、Chrome。以下為開發及隔離測試環境，無線上流量。

|執行|結果|
|---|---|
|dotnet build、dotnet test|建置零警告、零錯誤。Domain 1、Application 1、API 整合 5，全數通過|
|dotnet ef database update、Compose --migrate|在獨立 SQL Server 空庫建立初始結構。兩帳號對同一版本並行更新，驗證一方 412，取得新版可再編輯|
|Identity 與圖片測試|驗證首次改密碼、停用、非管理員、CSRF、過期及缺少 If-Match、還原、圖片格式大小及錯誤歸屬|
|C# MCP 用戶端|通過 PKCE 授權、四項工具、重送、衝突、雙向讀回、稽核與停用後既有 Bearer 被拒|
|Inspector 2.19.0|經 Nginx HTTPS 實際 list tools 及 create_place 回傳 200。Schema portability 回報 0 errors、48 warnings，未認證所有用戶端相容|
|npm run lint、npm run typecheck、npm run build、npm test|通過。1 項 Vitest，涵蓋名稱、金額、座標、網址。Vite 移除 Zod 註解有非阻斷提示|
|npm run test:e2e|4 項通過。360、390、1586 寬登入、新增、上傳、修改、搜尋與橫向溢出，另驗證雙分頁草稿保留及合併|
|docker compose build、up、nginx -t、/health|通過。重新啟動 API 後相片 SHA-256 不變。PowerShell 備份、VERIFYONLY、另一組全新 volumes 還原成功。還原庫 3 筆，私人模式訪客清單及圖片 401，登入可取回相同圖片|
|node tests/load.mjs|本機 Nginx HTTPS，3 筆景點，30 個獨立請求環境各預熱 1 次後各送 10 次，共 300 筆清單請求 p95 42.2 ms。僅小型資料集，不外推到正式環境|

## 視覺比對

[1586 × 992](ui-review/1586.png) 的頂欄高 66px，三欄約 270、714、602px。依 final.png 使用淺灰左欄、藍色編號連線與縮圖，分類取代日期，右欄改為 P0 相簿及地圖外連。畫面來自開發示例資料。後續頂欄增加選取景點與更新時間。 [360px](ui-review/360.png) 及 [390px](ui-review/390.png) 改為單欄與導覽抽屜。已調整窄螢幕選單截字。

## 尚未驗收

真實手機硬體、外部 AI 產品登入及方案相容性、外網可信 TLS、正式環境長時間串流與效能、排程持續運作、異地災難復原。目標應用尚未指定，也沒有對外部署網域。未建立付費資源。

## 真實協作驗收
邀請加入與登入不列入編輯者。兩個帳號分別建立與修改行程，驗證只變更一站的署名。首頁不顯示旅遊工具。

## 每日行程操作
390px 訪客從側欄登入後新增日期，重整確認保留。測試重複日期、單站加入與移除、整天刪除的取消與確認，以及刪除後重整。
