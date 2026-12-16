# 專案工作規則

每次在此專案或其子目錄開始新工作階段時，先完整讀取以專案根目錄為基準的 [git-feature-flow](.agents/skills/git-feature-flow/SKILL.md)。不需等待使用者指定 skill。

實作功能、修復錯誤或重構時，自動依該 skill 執行。每個功能在修改程式前先開獨立分支，測試通過後提交、推送、合併回主分支並驗證遠端結果。使用者明確指定的分支與停止點優先。

僅開啟專案、問答、審查、規劃、預覽設計或只修改文件時，仍須讀取該 skill，但不自動開分支、提交、推送或合併。

## 架構及驗證

- 依規格第 11 節維持單一 repository。frontend/src/features 依功能安置 Vue 3 SFC、嚴格 TypeScript、Zod、API 與狀態，跨功能共用才放 shared。使用 npm、Tailwind、Pinia、Vue Router，HTTP 走 shared/api/http.ts。不可另建平行專案。
- backend/src 固定 Travel.Api → Application → Domain，Infrastructure 實作 Application 介面。Web 與 MCP 共用 Service，禁止 Controller 或工具直接讀寫資料庫。SQL Server 交易含稽核及版本檢查。變更主要技術、架構或權限先確認。
- 在 frontend 執行 npm ci、npm run lint、npm run typecheck、npm run build、npm test、npm run test:e2e。後端進入 backend 執行 dotnet tool restore、dotnet restore --locked-mode、dotnet build、dotnet ef database update -p src/Travel.Infrastructure -s src/Travel.Api、dotnet test。環境與可寫測試資料庫設定見 README，禁止用正式庫或 InMemory 替代。
- 檢查 docker compose config -q，更新 docs 內的架構與驗收結果。不得提交憑證、密碼、uploads、node_modules、bin、obj 或 dist。
