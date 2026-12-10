----------------------------- MODULE EgressOnce -----------------------------
\* 小模型：SEC-DEC-20261114-01 一次性語意（EgressTicket.Consume 與
\* EgressPreviewStore.Claim）的狀態機抽象。
\*
\* 對應實作：
\*   - TicketConsume  <-> Judicial3.Ai.EgressTicket.Consume（Interlocked 恰一次）
\*   - PreviewClaim   <-> Judicial3.Ai.EgressPreviewStore.Claim
\*                        （ConcurrentDictionary.TryRemove 原子取得＋雜湊/範圍複核）
\*   - PreviewExpire  <-> EgressPreviewStore TTL 到期移除（逾時即失效）
\*
\* 狀態：NOT_VERIFIED（2026-12-11 本機無 Java，TLC 未執行）。
\* 執行中的驗證以 EgressConcurrencyPropertyTests（FsCheck 併發屬性）替代；
\* 有 Java 時以 `java -cp tla2tools.jar tlc2.TLC EgressOnce.tla` 驗證 spec 三條不變量。

EXTENDS Naturals

VARIABLES ticket, preview, consumeOk, claimOk

TicketStates  == {"issued", "consumed"}
PreviewStates == {"absent", "pending", "claimed", "expired"}

Init ==
    /\ ticket    = "issued"
    /\ preview   = "absent"
    /\ consumeOk = 0
    /\ claimOk   = 0

\* 票據消費：issued -> consumed，原子恰一次；consumed 後再試不改變狀態、不計成功。
TicketConsume ==
    IF ticket = "issued"
    THEN /\ ticket'    = "consumed"
         /\ consumeOk' = consumeOk + 1
    ELSE /\ UNCHANGED ticket
         /\ UNCHANGED consumeOk

\* 預覽註冊：absent -> pending（Register）。
PreviewRegister ==
    /\ preview = "absent"
    /\ preview' = "pending"
    /\ UNCHANGED <<ticket, consumeOk, claimOk>>

\* 預覽領取：pending -> claimed（Claim 的 TryRemove 恰一次）；
\* absent/claimed/expired 一律拒絕且不改變狀態。
PreviewClaim ==
    IF preview = "pending"
    THEN /\ preview' = "claimed"
         /\ claimOk' = claimOk + 1
    ELSE /\ UNCHANGED preview
         /\ UNCHANGED claimOk
    /\ UNCHANGED <<ticket, consumeOk>>

\* TTL 到期：pending -> expired；已 claimed 不回頭。
PreviewExpire ==
    /\ preview = "pending"
    /\ preview' = "expired"
    /\ UNCHANGED <<ticket, consumeOk, claimOk>>

Next ==
    \/ TicketConsume
    \/ PreviewRegister
    \/ PreviewClaim
    \/ PreviewExpire

Spec == Init /\ [][Next]_<<ticket, preview, consumeOk, claimOk>>

\* ---- 不變量 ----
\* 票據恰一次：成功消費至多一次，且 consumed 恰與成功過一次等價。
AtMostOnceConsume == consumeOk <= 1
ConsumeConsistent == (ticket = "consumed") <=> (consumeOk = 1)

\* 預覽恰一次：成功領取至多一次，且 claimed 恰與成功過一次等價。
AtMostOnceClaim == claimOk <= 1
ClaimConsistent == (preview = "claimed") <=> (claimOk = 1)

\* 過期不可復活由 PreviewExpire/Claim 的 guard 保證：
\* expired 後 PreviewClaim 走 ELSE 分支（不變量 ClaimConsistent 涵蓋此點）。

=============================================================================
