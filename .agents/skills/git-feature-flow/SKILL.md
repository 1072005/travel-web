---
name: git-feature-flow
description: 在此專案實作新功能、修復錯誤或重構時使用。每個功能獨立開 Git 分支，測試後自動提交、推送並合併回主分支。純問答、審查、規劃、設計預覽及只改文件不自動發布。使用者指定的分支與停止點優先。
---

# Git 功能分支流程

每個獨立功能跑完一次流程再開始下一個。功能所需的程式、測試及文件放在同一分支。使用者若要求只做本機修改、禁止推送或只開 PR，依其限制停止。

## 開始實作前

1. 執行 `git status -sb`、`git remote -v`、`git worktree list`，確認專案、origin 推送目標及既有變更。執行 `git fetch origin` 和 `git ls-remote --symref origin HEAD refs/heads/master refs/heads/main`。任何命令失敗先排除原因，不把連線錯誤當成分支不存在。
2. 以下以 BASE 代表主分支、FEATURE 代表功能分支，執行時替換為實際名稱。優先使用遠端 master。若無 master 且遠端 HEAD 明確指向現有 main，使用 main 並告知使用者。若使用者明確限定只能合併到 master，或目標不明，先釐清，不自行建立或改名主分支。
3. 記下起始分支、既有檔案與暫存狀態。不要清除、暫存或發布他人變更。若有既有修改或本機主分支含未推送提交，使用隔離的 Git worktree 從 origin/BASE 開發，遵循環境的 worktree 路徑與附加規則。必要的未追蹤規格或設計圖可從原目錄唯讀參照。
4. 使用未占用的 `codex/短英文功能名稱`，例如 `codex/place-search`。乾淨工作區執行 `git switch -c FEATURE origin/BASE --no-track`，隔離時改用 `git worktree add --no-track -b FEATURE PATH origin/BASE`。續做同一功能時先核對既有分支與提交範圍，避免重複開分支。

## 實作、驗證、發布

1. 依專案規範實作並補上回歸測試。從 README、CI 和專案設定找出適用的測試、型別檢查、lint 及建置命令。介面變更另驗證主要操作及手機版。沒有測試框架時執行可重現的功能驗證。檢查失敗就修正重跑，無法驗證時保留現場並說明阻礙，勿提交、推送或合併未驗證的變更。
2. 檢查 `git status --short` 與 `git diff`。只用 `git add -- PATHS` 或分段暫存納入此次功能。檢查 `git diff --cached --check`、`git diff --cached`，排除憑證、私密資料、依賴目錄、建置產物及無關修改。確認暫存內容與通過測試的版本一致。沒有變更不建立空提交。
3. 使用具體訊息提交，例如 `git commit -m "feat: 新增景點搜尋"`。重新 fetch，審查 `git log --oneline origin/BASE..HEAD` 與 `git diff --stat origin/BASE...HEAD`。若主分支已前進，先在功能分支合併 origin/BASE 並重跑驗證。確認後執行 `git push -u origin FEATURE`。
4. 在乾淨工作區切換 BASE，若本機不存在則從 origin/BASE 建立追蹤分支。執行 `git merge --ff-only origin/BASE` 並核對 HEAD 等於 origin/BASE。若 BASE 在其他工作區使用或本機含額外提交，改在隔離工作區以 `git switch --detach origin/BASE` 整合，保留原工作區。
5. 執行 `git merge --no-ff FEATURE -m "Merge FEATURE into BASE"`，檢查合併結果並重跑相關測試。通過後執行 `git push origin HEAD:refs/heads/BASE`。若遠端已前進，重新 fetch，以最新遠端為基準重新整合、測試再推送。避免重複合併已納入的提交。
6. 再次 fetch，以 `git merge-base --is-ancestor FEATURE origin/BASE` 確認成功，並查核遠端主分支 SHA。回報功能分支、提交 SHA、實際測試結果及遠端合併狀態。保留功能分支供追溯。

## 例外處理

- 每一步成功才進下一步。遇到衝突先理解雙方修改，能確定語意才解決並重測。不可強推、硬重設、略過檢查或捨棄使用者工作。
- 遠端要求 PR 時，依儲存庫規則建立或沿用 FEATURE 到 BASE 的 PR，遵循審查及 CI 要求。獲准後才合併。若仍需審核或權限，提供連結與待辦，清楚標示尚未合併。平台採 squash 或 rebase 時以已合併 PR 的結果提交及遠端內容驗證。
