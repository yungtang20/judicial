# judicial3 核心 Tickets v0.3 — 不含網站逆向研究

歷史原 Ticket 02、14 已搬往獨立 Web RE Agent；以下可單獨開發，不等待研究成果。

| 新票號 | 舊票號 | Ticket | Blocked by |
|---|---|---|---|
| Core 01 | 舊 01 | [01｜P0｜盤點本地現況、保全資料並建立 Round 0 基線](tickets/01-baseline-round0.md) | None（可立即開始） |
| Core 02 | 舊 03 | [02｜P0｜安全 AI 出站：每次預覽與核准、未授權阻擋](tickets/02-ai-privacy-gate.md) | Ticket 01 |
| Core 03 | 舊 04 | [03｜P1｜開放式第一題→真實回答→關閉重開仍保存](tickets/03-open-question-qa.md) | Ticket 01 |
| Core 04 | 舊 05 | [04｜P1｜可查核候選罪名／要件／法源，人工確認](tickets/04-candidate-legal-source.md) | Ticket 02, Ticket 03 |
| Core 05 | 舊 06 | [05｜P2｜共同法律爭點藍圖，一題可對應多要件、多罪名](tickets/05-issue-blueprint.md) | Ticket 03, Ticket 04 |
| Core 06 | 舊 07 | [06｜P2｜三行式問答卡與重生成／重構／追問正確行為](tickets/06-three-line-actions.md) | Ticket 03, Ticket 05 |
| Core 07 | 舊 08 | [07｜P2｜依答句補缺、不重問、未知自動最多一次](tickets/07-adaptive-followups.md) | Ticket 06 |
| Core 08 | 舊 09 | [08｜P3｜多事件順序、追加告訴確認、不提告止擴張](tickets/08-multi-events-complaint.md) | Ticket 07 |
| Core 09 | 舊 10 | [09｜P3｜傳聞來源、客觀矛盾及主觀犯意的中立問句](tickets/09-evidence-hearsay.md) | Ticket 07 |
| Core 10 | 舊 11 | [10｜P4｜要件／爭點／事件／問答完整性可追溯對照](tickets/10-coverage-audit.md) | Ticket 05, Ticket 07, Ticket 08, Ticket 09 |
| Core 11 | 舊 12 | [11｜P4｜依法定角色與場次提示程序，由承辦人確認履行](tickets/11-procedure-role.md) | Ticket 03, Ticket 07 |
| Core 12 | 舊 13 | [12｜P5｜按實際順序形成筆錄草稿、人工更正與可回退輸出](tickets/12-interview-export.md) | Ticket 10, Ticket 11 |
| Core 13 | 新增 | [13｜R&D｜Legal-Skills-Chinese 法域適用性與 A/B 評測](tickets/13-legal-skills-fit-eval.md) | Ticket 01（不阻擋 Core 04–12） |

狀態：草稿，待指定本地工作目錄／GitHub issue tracker 後才可發布。保留本地 dirty tree；只允許經驗證的最小修改。

**v0.3 新增**：原先遺漏的 `THUYRan/Legal-Skills-Chinese` 是法律推理方法論參考，不屬於三站逆向工程；另以 Core 13 驗證其臺灣適用性。任何未驗證的外部推理流程不得直接進入核心。
