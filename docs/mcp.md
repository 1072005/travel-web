# 遠端 MCP

使用 ModelContextProtocol.AspNetCore 2.4.1、OpenIddict 7.10.1、Stateless Streamable HTTP。/mcp 只接受 OAuth Bearer。禁止把網站 Cookie、密碼或 token 放入提示詞。外部用戶端需要可達的 HTTPS 站台與可信憑證。

1. 設定 ISSUER 為站台來源、CLIENT_ID 為唯一的公開用戶端識別、CALLBACK 為應用程式的確切 redirect URI。執行 `docker compose run --rm api --register-client`。同一 Client ID 會更新權限與回呼。每個應用程式各自註冊。沒有自動動態註冊。
2. 用戶端設定 ISSUER 後接 /mcp，從 401 WWW-Authenticate 讀取 /.well-known/oauth-protected-resource/mcp 與 /.well-known/oauth-authorization-server。以授權碼流程請求 /connect/authorize，指定 PKCE S256、state、resource 為完整 MCP URI、scope 為 places.read 和／或 places.write。使用者登入並確認同意。用戶端驗證 state，以 code、client_id、redirect_uri、code_verifier POST /connect/token。到期後重新授權。
3. SDK 驗證 issuer、audience、有效期與 token 記錄。每次呼叫複查帳號。讀與寫分別檢查 scope。沒有刪除、下載 URL、上傳圖片或帳號管理工具。

|工具|參數|
|---|---|
|list_places|keyword、category、status、page 選填|
|get_place|place_id|
|create_place|request_id、name、category、可選 fields 物件，採 REST 欄位|
|update_place|place_id、expected_version、changes 物件，只傳指定欄位|

structuredContent 包含 code、places 與 error。使用者查到重名時需確認 ID。建立重試請沿用相同 request_id 和相同欄位順序與內容，舊版修改回傳 412。示例 `{"request_id":"demo-001","name":"大阪城","category":"景點","fields":{"durationMinutes":90}}`。

## Inspector 驗證

frontend/tests/inspector.mjs 限本機測試，使用範例回呼、client ID 與 localhost:8443。先在獨立測試目錄安裝 @modelcontextprotocol/inspector@2.19.0，使用符合該套件 engines 的 Node 22 修補版本。將 INSPECTOR_CLI 指向該套件下 clients/cli/build/index.js，NODE_EXTRA_CA_CERTS 指向開發用 fullchain.pem，BootstrapPassword 使用隔離測試密碼。從 frontend 執行 `node tests/inspector.mjs` 或 `node tests/inspector.mjs tools/call --tool-name create_place --tool-arg request_id=demo-001 name=Osaka category=景點`。測試授權自動同意，勿用正式帳號。

已測 SDK 用戶端與 Inspector。尚未以使用者實際 AI 應用或手機帳號完成授權、查詢、寫入。需於目標應用確認支援自訂 client ID、PKCE、回呼、scope 及寫入，再以低權限帳號重測。

## Meta Muse
請為 Muse 使用獨立 ClientId 和 HTTPS Callback。以管線把隨機密碼傳入 docker compose run --rm -T api --register-client --secret-stdin，密碼不可寫進 Git。仍需 PKCE S256。更換臨時網域後須同步更新 Issuer、重新註冊並重新授權。
