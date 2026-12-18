# HTTP 合約

新增行程與旅伴端點同樣適用下方同源與 CSRF 設定。

|路徑|行為|
|---|---|
|GET itinerary|日期、標題、版本、每日有序 items、站點內容與瀏覽器地圖配置|
|PUT itinerary/{yyyy-MM-dd}|title、items，每站帶 placeId、startTime、endTime（HH:mm:ss）、note。新日期免版本，既有日期需 If-Match|
|DELETE itinerary/{yyyy-MM-dd}|帶當日版本，只移除當日安排|
|GET companions|旅伴公開別名、頭像狀態、共用標題版本、實際編輯者 editors 與最後儲存時間 lastEdit（初始為 null）|
|PUT companions/title|title，已有版本帶 If-Match|
|POST companions/invite、companions/join|管理員傳 userName 取得一次性 id 及 token，加入時傳 id、token、password|
|POST companions/{id}/avatar、GET companions/avatar/{alias}|上傳本人頭像或管理員設定頭像、依瀏覽權限讀取|

同源 /api/v1，JSON 使用 camelCase。開發環境可查 /openapi/v1.json。GET auth/csrf 回傳 token；保留 Cookie 並在所有非 GET 請求附加 X-CSRF。身分切換後重新取 token。輸入只傳明列的業務欄位。景點版本為 Base64，If-Match 以雙引號包住。建立以外的景點與圖片寫入成功後使用回應中的新 version。

|路徑|行為|
|---|---|
|GET auth/me|Actor 或訪客 204|
|POST auth/login、auth/logout、auth/change-password|登入傳 userName 與 password，改密碼傳 oldPassword 與 password|
|GET、POST admin/users|列出帳號、以 userName 與 password 建立|
|PATCH admin/users/{id}、POST admin/users/{id}/reset-password|傳 isActive 布林值或 password。管理員專用|
|GET places|keyword、category、status、page、size。預設第 1 頁 20 筆，最多 100，按更新時間倒序|
|POST places|建立，201|
|GET、PATCH、DELETE places/{id}|讀取、部分更新、軟刪除|
|POST places/{id}/images|multipart file、altText，201。10 MB、兩千萬像素、最多十張|
|GET、PATCH、DELETE places/{id}/images/{imageId}|讀取 WebP，修改 altText、sortOrder（從 0 開始）、isCover=true，或刪除|
|GET admin/audit-logs?page=1|每頁 20 項，包含操作者 GUID、來源與異動前後快照|
|POST admin/places/{id}/restore|使用刪除紀錄 afterJson 中的 Version，限管理員|

建立範例

```json
{"name":"大阪城","category":"景點","status":"Confirmed","estimatedCost":600,"currency":"JPY","durationMinutes":90}
```

回應結構範例（版本與 ID 僅示意）

```json
{"id":"393d7864-f636-4c89-9742-599de2237c38","version":"AAAAAAAAAAE=","updatedAt":"2026-12-16T08:00:00Z","data":{"name":"大阪城","category":"景點","status":"Confirmed","estimatedCost":600,"currency":"JPY","durationMinutes":90,"description":null,"address":null,"latitude":null,"longitude":null,"openingHoursNote":null,"mapUrl":null,"websiteUrl":null},"images":[],"editor":null}
```

PATCH 傳如 `{"description":"公園散步"}`，省略欄位不改，選填欄位傳 null 可清除。名稱最多 200 字，說明 4000 字，地址 500 字。分類為景點、餐廳、購物、住宿、交通、運動、其他，狀態為 Proposed、Confirmed、Visited、Skipped。連結僅 http 或 https。

ProblemDetails 錯誤以 HTTP 狀態判斷。400 格式或 CSRF、401 需登入、403 無權或需改密碼、404 查無資源、409 重複或上限、412 版本衝突、413 圖片過大、415 不支援、428 缺少版本、429 限速。412 時保留草稿，重新查詢後再決定合併。

PUT /api/v1/auth/display-name 僅能修改本人公開暱稱，displayName 最多 24 字，留空移除。需登入並提供 CSRF。

## 多人規劃
GET /api/v1/planning/{yyyy-MM-dd} 依原行程順序回傳 slots 和 routes。訪客可看共同路線及票數。登入後才取得提案者、本人投票與個人路線。POST 同一路徑須附 X-CSRF、action 與 slotId，成功回傳新狀態。

| 操作 | 欄位 |
| --- | --- |
| propose | placeId、note、requestId，重試沿用相同內容和識別碼 |
| vote、choice | candidateId，清除傳 null。version 分別取 voteVersion、choiceVersion。choice 可加 skip |
| edit、withdraw | candidateId、候選 version。edit 另傳 note |
| time | start、end、version 取 revision，有效票須 confirm 才能轉為待確認 |
| finalize、reopen | version 取 revision。定案指定 candidateId，限管理員 |

POST /api/v1/planning/{yyyy-MM-dd}/estimate?key=preview 由使用者確認後呼叫，將路線座標交由 OSRM 計算開車里程、分鐘與時間不足的路段。沒有路況保證。查不到時保留空檔資訊。

## 每日旅館

GET /api/v1/itinerary 的每日資料以及 GET /api/v1/planning/{date} 回傳 hotel，未設定時為空。登入後用 PUT /api/v1/itinerary/{date}/hotel/{placeId} 設定或更換，DELETE /api/v1/itinerary/{date}/hotel 取消。兩者需 X-CSRF、If-Match 當日版本。只接受已有經緯度且未刪除的共用地點。回應 412 時先重讀當日資料。
