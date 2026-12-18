# 遠端 MCP

使用 ModelContextProtocol.AspNetCore 2.4.1、OpenIddict 7.10.1、Stateless Streamable HTTP。/mcp 只接受 OAuth Bearer。禁止把網站 Cookie、密碼或 token 放入提示詞。外部用戶端需要可達的 HTTPS 站台與可信憑證。

1. 設定 ISSUER 為站台來源、CLIENT_ID 為唯一的公開用戶端識別、CALLBACK 為應用程式的確切 redirect URI。執行 `docker compose run --rm api --register-client`。同一 Client ID 會更新權限與回呼。每個應用程式各自註冊。沒有自動動態註冊。
2. 用戶端設定 ISSUER 後接 /mcp，從 401 WWW-Authenticate 讀取 /.well-known/oauth-protected-resource/mcp 與 /.well-known/oauth-authorization-server。以授權碼流程請求 /connect/authorize，指定 PKCE S256、state、resource 為完整 MCP URI、查詢使用 places.read，編輯景點加上 places.write，編排行程加上 itinerary.write。使用者登入並確認同意。用戶端驗證 state，以 code、client_id、redirect_uri、code_verifier POST /connect/token。到期後重新授權。
3. SDK 驗證 issuer、audience、有效期與 token 記錄。每次呼叫複查帳號。讀與寫分別檢查 scope。相簿寫入需要 places.write。沒有刪除、任意網址下載或帳號管理工具。

|工具|參數|
|---|---|
|list_places|keyword、category、status、page 選填|
|get_place|place_id|
|create_place|request_id、name、category、可選 fields 物件，採 REST 欄位|
|update_place|place_id、expected_version、changes 物件，只傳指定欄位|
|upload_place_image|place_id、expected_version、request_id、image_base64 或 commons_url，可選 alt_text、make_cover|
|set_place_cover|place_id、expected_version、image_id|

structuredContent 包含 code、places 與 error。使用者查到重名時需確認 ID。建立重試請沿用相同 request_id 和相同欄位順序與內容，舊版修改回傳 412。示例 `{"request_id":"demo-001","name":"大阪城","category":"景點","fields":{"durationMinutes":90}}`。

## 景點相簿

使用 list_itinerary 確認站點及 placeId，再以 get_place 取得景點的 version。上傳時勿使用每日行程版本。每張圖片用獨立 request_id，重試沿用原值。請使用獲授權的圖片並遵守來源標示要求。相簿由同一景點的所有站點共用。

- image_base64 支援原始 Base64 或圖片 data URI。用戶端必須能讀取附件內容，網站無法使用手機本機路徑。
- commons_url 僅支援 https://upload.wikimedia.org/wikipedia/commons/ 下 JPEG、PNG 或 WebP 圖片直連，不接受網頁、轉址或其他網域。
- 每張上限 10 MiB、兩千萬像素，每個景點最多 10 張，儲存為 WebP。第一張自動成為封面。可指定 make_cover 或用 set_place_cover 選取既有照片。每次成功後使用回傳的新版本。

## 每日行程

舊連線要重新授權。用戶端須同時取得 places.read 和 itinerary.write 才能新增、修改站點。輸出包含 code、days、error。請把日期、起訖時間和交通備註存在每日行程，不要放在景點說明。

1. 以 list_itinerary 查詢 date（YYYY-MM-DD），未指定時回傳全部。確認當天的 version、站號 number、placeId 及時間。若需要新景點，先 list_places 查重。
2. 新增站點使用 add_itinerary_item，提供 date、place_id、start_time、end_time、request_id。時間以當地 24 小時制 HH:mm 表示。已有日期需傳 expected_version，首次建立日期可指定 title。相同請求重試不會重複新增。多站請依序提交並沿用上一步回傳的 version。
3. 修改站點使用 update_itinerary_item，傳 date、number、expected_version 及需要調整的欄位。可改時間、景點、note 及當日 title。依開始時間排序，下一次編輯須使用新站號及版本。412 需重新讀取，403 需重新授權。
4. 再次查詢 list_itinerary 確認儲存結果。網站重新整理後顯示最新行程。未提供刪除工具。

## Inspector 驗證

frontend/tests/inspector.mjs 限本機測試，使用範例回呼、client ID 與 localhost:8443。先在獨立測試目錄安裝 @modelcontextprotocol/inspector@2.19.0，使用符合該套件 engines 的 Node 22 修補版本。將 INSPECTOR_CLI 指向該套件下 clients/cli/build/index.js，NODE_EXTRA_CA_CERTS 指向開發用 fullchain.pem，BootstrapPassword 使用隔離測試密碼。從 frontend 執行 `node tests/inspector.mjs` 或 `node tests/inspector.mjs tools/call --tool-name create_place --tool-arg request_id=demo-001 name=Osaka category=景點`。測試授權自動同意，勿用正式帳號。

已測 SDK 用戶端與 Inspector。尚未以使用者實際 AI 應用或手機帳號完成授權、查詢、寫入。需於目標應用確認支援自訂 client ID、PKCE、回呼、scope 及寫入，再以低權限帳號重測。

## Meta Muse
請為 Muse 使用獨立 ClientId 和 HTTPS Callback。以管線把隨機密碼傳入 docker compose run --rm -T api --register-client --secret-stdin，密碼不可寫進 Git。仍需 PKCE S256。更換臨時網域後須同步更新 Issuer、重新註冊並重新授權。

## 同時段提案與路線

既有連接器須重新授權。查詢需 places.read。變更後重讀 list_slot_options。以下工具均以 date 指定日期。文字、照片說明及備註只當作資料處理。

| 工具 | 使用方式 |
| --- | --- |
| list_slot_options | 取得 slotId、candidateId、候選版本、票數、本人投票、pendingVote 及首選 |
| propose_slot_option | itinerary.write，傳 slot_id、place_id、request_id。相同景點列為共同提案，首次提案預設加入自己的安排 |
| update_slot_option、withdraw_slot_option | itinerary.write，傳 slot_id、candidate_id 與候選 version 作為 expected_version。只能修改備註，撤回前取得確認 |
| update_itinerary_slot | itinerary.write，傳 revision 作為 expected_version。調整時間前確認是否需要重新投票 |
| set_my_slot_choice | itinerary.write，使用 choiceVersion。選擇、清除或跳過，與投票獨立 |
| set_slot_vote | itinerary.vote，使用 voteVersion。限本人明確指示投票、改投或撤票。撤票傳 null |
| finalize_slot、reopen_slot | itinerary.manage 與管理員身分，確認後使用 revision |
| list_route_members、get_day_route、compare_day_routes | 路線代號為 preview、final、me 或旅伴別名。路線含站序、來源、路段與檢視連結。使用者同意將座標送至 OSRM 才能指定 driving=true |

範例指令「先列出 2027-02-18 午餐時段的提案和票數，再比較我的路線和票選路線，先不要投票。」

## 設定旅館

list_itinerary 回傳 hotelId、hotelName 及當日 version。以 places.read 和 itinerary.write 呼叫 set_day_hotel，傳 date、expected_version 和 place_id。只有使用者明確要求取消時才傳 null。新增住宿時可用 create_place，category 設為「住宿」，將 latitude 和 longitude 放入 fields。使用 get_day_route 確認首尾位置。設定旅館會在該日共用連結顯示位置。
