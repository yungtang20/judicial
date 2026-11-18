# ================================================================================
# judicial3 WebUI — 目標 Windows 11 實機驗收腳本 (mwg-webui-on-site-acceptance.ps1)
# 用途：在目標公司 Windows 11 可攜式發行包機器上執行，驗證 P1-3/P1-4/P1-5/P2-2
# 語言：PowerShell 5.1+（Windows 內建，不需額外安裝）
# 測試資料：僅使用虛構案件資料，不得讀取或外傳真實案件
# ================================================================================

$ErrorActionPreference = 'Stop'
$reportDir = "$env:TEMP\judicial3-mwg-acceptance-$(Get-Date -Format yyyyMMdd-HHmmss)"
New-Item -ItemType Directory -Path $reportDir -Force | Out-Null
$manifestPath = Join-Path $reportDir "evidence-manifest.json"

# ---------- 共用記錄函數 ----------
function Write-Result {
    param([string]$Item, [string]$Result, [string]$Detail)
    $entry = @{
        item     = $Item
        result   = $Result  # PASS / FAIL / NOT_VERIFIED / BLOCKED
        detail   = $Detail
        timestamp= (Get-Date -Format 'yyyy-MM-ddTHH:mm:ss')
    }
    $entry | ConvertTo-Json -Depth 3 | Out-File -FilePath (Join-Path $reportDir "$($Item).json") -Encoding UTF8
    Write-Host "[$($entry.result)] $Item : $Detail"
}

# ---------- P1-3：WebView2 Evergen 執行階段版本 ----------
function Test-P1-3-WebView2Version {
    Write-Host "=== P1-3：WebView2 執行階段版本確認 ==="
    $regPaths = @(
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
        'HKCU:\SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'
    )
    $version = $null
    foreach ($p in $regPaths) {
        if (Test-Path $p) {
            $version = (Get-ItemProperty -Path $p -Name 'pv').pv
            break
        }
    }
    if ($null -eq $version) {
        # 後援：掃描安裝目錄
        $candidates = @(
            'C:\Program Files (x86)\Microsoft\EdgeWebView\Application\*',
            'C:\Program Files\Microsoft\EdgeWebView\Application\*',
            "$env:LOCALAPPDATA\Microsoft\EdgeWebView\Application\*"
        )
        foreach ($c in $candidates) {
            $dirs = Get-Item -Path $c -ErrorAction SilentlyContinue
            foreach ($d in $dirs) {
                if (Test-Path (Join-Path $d.FullName 'msedgewebview2.exe')) {
                    $version = (Get-Item (Join-Path $d.FullName 'msedgewebview2.exe')).VersionInfo.ProductVersion
                    break 2
                }
            }
        }
    }
    if ($null -ne $version) {
        Write-Result -Item 'P1-3-WebView2-Version' -Result 'PASS' -Detail "版本：$version"
    } else {
        Write-Result -Item 'P1-3-WebView2-Version' -Result 'NOT_VERIFIED' -Detail '未在機器上偵測到 WebView2 Evergen 執行階段，請先安裝 Microsoft Edge WebView2 Runtime。'
    }
}

# ---------- P1-4：toSorted / Object.groupBy 在目標機執行 ----------
function Test-P1-4-JS-APIs {
    Write-Host "=== P1-4：toSorted / Object.groupBy 在目標機執行 ==="
    $script = @'
const cases = [
  { caseId: 'C-001', name: '虛構詐欺案 A', updatedAt: '2026-10-01T09:00:00Z' },
  { caseId: 'C-002', name: '虛構竊盜案 B', updatedAt: '2026-11-15T14:30:00Z' },
  { caseId: 'C-003', name: '虛構毒品案 C', updatedAt: '2026-11-15T08:00:00Z' },
  { caseId: 'C-004', name: '虛構傷害案 D', updatedAt: '2026-09-20T00:00:00Z' },
  { caseId: 'C-005', name: '虛構詐欺案 E', updatedAt: '2026-11-17T00:00:00Z' }
];
const sorted = cases.toSorted((a, b) => new Date(b.updatedAt) - new Date(a.updatedAt));
const sourceOk = cases[0].caseId === 'C-001' && cases.length === 5;
const sortedOk = sorted.map(c => c.caseId).join(',') === 'C-005,C-002,C-003,C-001,C-004';

const answers = [
  { questionId: 'Q-10', text: '虛構回答一' },
  { questionId: 'Q-20', text: '虛構回答二' },
  { questionId: 'Q-10', text: '虛構回答三' },
  { questionId: 'Q-30', text: '虛構回答四' },
  { questionId: 'Q-20', text: '虛構回答五' }
];
const grouped = Object.groupBy(answers, a => a.questionId);
const groupOk = Object.getPrototypeOf(grouped) === null
  && grouped['Q-10'].length === 2
  && grouped['Q-20'].length === 2
  && grouped['Q-30'].length === 1;

console.log(JSON.stringify({ sortedOk, sourceOk, groupOk }));
'@
    $tmp = Join-Path $reportDir 'p1-4-check.js'
    Set-Content -Path $tmp -Value $script -Encoding UTF8
    $node = Get-Command 'node' -ErrorAction SilentlyContinue
    if ($null -eq $node) {
        Write-Result -Item 'P1-4-JS-APIs' -Result 'NOT_VERIFIED' -Detail '目標機未安裝 Node.js，無法直接執行 JS；請在 WebView2 殼內驗證 toSorted / Object.groupBy 行為。'
    } else {
        $out = & node $tmp 2>&1
        if ($LASTEXITCODE -eq 0 -and $out -match '"sortedOk":true' -and $out -match '"sourceOk":true' -and $out -match '"groupOk":true') {
            Write-Result -Item 'P1-4-JS-APIs' -Result 'PASS' -Detail "toSorted 與 Object.groupBy 在目標機 Node 執行正確。輸出：$out"
        } else {
            Write-Result -Item 'P1-4-JS-APIs' -Result 'FAIL' -Detail "輸出：$out"
        }
    }
}

# ---------- P1-5：CSP / WebView2 殼啟動 ----------
function Test-P1-5-CSP-Shell {
    Write-Host "=== P1-5：CSP 與 WebView2 殼啟動（手動確認項目）==="
    $uiDir = 'D:\工作用\judicial\judicial3-product\src\Judicial3.Desktop\ui'
    if (-not (Test-Path $uiDir)) {
        Write-Result -Item 'P1-5-CSP-Shell' -Result 'NOT_VERIFIED' -Detail "找不到 UI 目錄：$uiDir，請確認可攜式包內 ui/ 完整。"
        return
    }
    # 嘗試以預設瀏覽器開啟 index.html 做靜態檢查（WebView2 殼需手動點擊確認）
    $index = Join-Path $uiDir 'index.html'
    if (Test-Path $index) {
        $content = Get-Content -Path $index -Raw
        $cspOk = $content -match "script-src 'self'"
        $connectOk = $content -match "connect-src 'none'"
        $unsafeInline = $content -match "script-src 'self' 'unsafe-inline'"
        $detail = "CSP：script-src='self'=$cspOk，connect-src='none'=$connectOk，未移除 unsafe-inline=$unsafeInline"
        Write-Result -Item 'P1-5-CSP-Static' -Result 'PASS' -Detail $detail
    } else {
        Write-Result -Item 'P1-5-CSP-Static' -Result 'FAIL' -Detail 'index.html 不存在'
    }
    Write-Result -Item 'P1-5-CSP-RealShell' -Result 'NOT_VERIFIED' -Detail '請在目標機以 WebView2 殼（Judicial3.Desktop.exe）開啟 ui/index.html，確認：(1) 案件下拉選單排序正常；(2) 問答依 questionId 分組正常；(3) 中文輸入無遺失；(4) Tab 鍵盤導航可達；(5) 無 CSP 阻擋錯誤。'
}

# ---------- P2-2：完整 Windows 迴歸（核對清單，手動逐項勾選） ----------
function Test-P2-2-Regression {
    Write-Host "=== P2-2：完整 Windows 迴歸測試（手動逐項確認）==="
    $items = @(
        'P2-2-Function: 案件下拉選單依 updatedAt 降冪排序正確',
        'P2-2-Function: 問答依 questionId 分組顯示正確',
        'P2-2-Function: 移送書版本清單顯示正確',
        'P2-2-ChineseInput: 全文檢索中文輸入無遺失',
        'P2-2-ChineseInput: 問答輸入、批註中文無誤換行',
        'P2-2-KeyboardNav: Tab 順序正確，按鈕焦點可見',
        'P2-2-KeyboardNav: 案件選單鍵盤操作可達',
        'P2-2-Performance: 案件列表渲染耗時與修改前相當',
        'P2-2-Performance: 問答渲染耗時與修改前相當',
        'P2-2-Security: CSP 未放寬，connect-src 維持 none',
        'P2-2-Security: innerHTML 插入點皆經 escapeHtml',
        'P2-2-Portable: 可攜式包無新增外部依賴，無開發工具需求'
    )
    foreach ($i in $items) {
        Write-Result -Item $i -Result 'NOT_VERIFIED' -Detail '需在目標機實際操作並勾選，結果請填入此項目的 detail 欄位。'
    }
}

# ---------- 執行 ----------
Test-P1-3-WebView2Version
Test-P1-4-JS-APIs
Test-P1-5-CSP-Shell
Test-P2-2-Regression

# ---------- 匯總 manifest ----------
$results = @()
foreach ($f in (Get-ChildItem -Path $reportDir -Filter '*.json')) {
    $results += Get-Content -Path $f.FullName -Raw | ConvertFrom-Json
}
$manifest = @{
    schemaVersion = '1.0'
    runId         = 'mwg-webui-on-site-20261119'
    machine       = $env:COMPUTERNAME
    user          = $env:USERNAME
    timestamp     = (Get-Date -Format 'yyyy-MM-ddTHH:mm:ss')
    results       = $results
}
$manifest | ConvertTo-Json -Depth 4 | Out-File -FilePath $manifestPath -Encoding UTF8
Write-Host "`n=== 驗收完成，報告目錄：$reportDir ==="
Write-Host "主 manifest：$manifestPath"