#!/usr/bin/env node
import { cpSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { spawnSync } from "node:child_process";
import { createHash } from "node:crypto";

const HERE = dirname(fileURLToPath(import.meta.url));
const PRODUCT = join(HERE, "..", "..");
const JUDICIAL = join(PRODUCT, "..");
const CASES = join(HERE, "LOOP4_CASES_v1.0.json");
const CURRENT_MANIFEST = join(PRODUCT, "evaluation", "legal-sources", "manifest.json");
const outputIndex = process.argv.indexOf("--output");
if (outputIndex < 0 || !process.argv[outputIndex + 1]) throw new Error("Usage: node run-ablation.mjs --output <directory>");
const OUTPUT = process.argv[outputIndex + 1];
mkdirSync(OUTPUT, { recursive: true });
const temp = mkdtempSync(join(tmpdir(), "judicial3-loop4-ablation-"));
const runLogs = [];

const ORIGINAL_ARTICLE_KEYS = new Set([
  "中華民國刑法#339", "洗錢防制法#15", "中華民國刑法#320", "中華民國刑法#277",
  "中華民國刑法#335", "中華民國刑法#337", "中華民國刑法#354", "中華民國刑法#309", "洗錢防制法#19"
]);
const ORIGINAL_LAW_NAMES = new Set(["中華民國刑法", "洗錢防制法"]);
const NEW_CATALOGS = ["TheftCatalog.cs", "HarmCatalog.cs", "DefamationCatalog.cs", "DrugCatalog.cs", "SearchSeizureCatalog.cs"];
const NEW_ID = /"(?:EMBEZZLEMENT|POSSESSION_AT_ACT_TIME|JUSTIFICATION|DAMAGE_|SERIOUS_HARM|INSULT_|DEFAMATION_|DRUG_|SEARCH_|SEIZURE_|THEFT_ATTEMPT)/;
const ORIGINAL_HARM_THEFT = `
        new("HARM_ACT", "傷害行為", "有傷害身體或健康的行為", "C0000001:277",
            ["C0000001:277"], "確認具體動作、對象與證據，不以傷勢反推行為人。",
            "請說明造成身體或健康傷害的具體行為及證據。"),
        new("HARM_INJURY", "身體或健康傷害結果", "造成身體或健康傷害", "C0000001:277",
            ["C0000001:277"], "保存傷勢、診斷與因果資料，區分既有疾病或其他原因。",
            "請提供傷勢、診斷與因果資料。"),
        new("THEFT_OBJECT", "他人動產", "被取走之物屬他人動產", "C0000001:320",
            ["C0000001:320"], "確認物品、所有人或持有人及性質，不與無主物或本人之物混同。",
            "請說明被取走的動產、所有人或持有人及價值。"),
        new("THEFT_TAKING", "竊取行為", "有竊取他人動產之行為", "C0000001:320",
            ["C0000001:320"], "查物品如何被取走、控制如何移轉及當時是否仍有占有。",
            "請說明涉及的物品、如何移動、時間地點與當時控制狀態。"),
        new("THEFT_INTENT", "不法所有意圖", "意圖為自己或第三人不法所有", "C0000001:320",
            ["C0000001:320"], "查取物時意圖、約定及後續處置；不因事後返還或未返還直接推定意圖。",
            "請說明當時移動或持有物品的目的、事前約定，以及事後處置或返還經過。")`;

function copyFiltered(source, target) {
  cpSync(source, target, {
    recursive: true,
    filter: (path) => !/[\\/](bin|obj)([\\/]|$)/.test(path)
  });
}

function run(command, args, logPath) {
  const result = spawnSync(command, args, { cwd: PRODUCT, encoding: "utf8", maxBuffer: 16 * 1024 * 1024 });
  const output = `${result.stdout ?? ""}${result.stderr ?? ""}`;
  writeFileSync(logPath, output);
  runLogs.push(logPath);
  if (result.status !== 0) throw new Error(`${command} ${args.join(" ")} failed (${result.status}); see ${logPath}`);
  return output;
}

try {
  copyFiltered(join(PRODUCT, "src"), join(temp, "src"));
  copyFiltered(join(PRODUCT, "tools", "Judicial3.UiHarness"), join(temp, "tools", "Judicial3.UiHarness"));
  for (const file of ["Directory.Build.props", "Directory.Packages.props"])
    cpSync(join(PRODUCT, file), join(temp, file));

  const analysisDir = join(temp, "src", "Judicial3.Legal", "Analysis");
  for (const file of NEW_CATALOGS) rmSync(join(analysisDir, file), { force: true });
  const offensePath = join(analysisDir, "OffenseCatalog.cs");
  let offense = readFileSync(offensePath, "utf8");
  offense = offense.replace(
    /private static readonly LegalElementDefinition\[\] Elements =\s*\[[\s\S]*?\];/,
    "private static readonly LegalElementDefinition[] Elements =\n        [.. FraudDebtCatalog.All, .. HarassmentCatalog.All, .. EvidenceCatalog.All, .. CivilRemedyCatalog.All];"
  );
  writeFileSync(offensePath, offense);

  const harassmentPath = join(analysisDir, "HarassmentCatalog.cs");
  let harassment = readFileSync(harassmentPath, "utf8");
  const arrayEnd = harassment.indexOf("    ];");
  if (arrayEnd < 0) throw new Error("Cannot reconstruct baseline HarassmentCatalog.");
  harassment = `${harassment.slice(0, arrayEnd)},\n${ORIGINAL_HARM_THEFT}\n${harassment.slice(arrayEnd)}`;
  writeFileSync(harassmentPath, harassment);

  const analyzerPath = join(analysisDir, "FraudDebtAnalyzer.cs");
  let analyzer = readFileSync(analyzerPath, "utf8");
  const theftStart = analyzer.indexOf('        ("THEFT",');
  const candidateEnd = analyzer.indexOf("    ];", theftStart);
  if (theftStart < 0 || candidateEnd < 0) throw new Error("Cannot reconstruct baseline candidates.");
  analyzer = `${analyzer.slice(0, theftStart)}        ("THEFT", "竊盜（研究候選）",\n            ["THEFT_OBJECT", "THEFT_TAKING", "THEFT_INTENT"])\n${analyzer.slice(candidateEnd)}`;
  writeFileSync(analyzerPath, analyzer);

  const plannerPath = join(temp, "src", "Judicial3.Legal", "Questions", "QuestionPlanner.cs");
  const planner = readFileSync(plannerPath, "utf8").split(/\r?\n/).filter(line => !NEW_ID.test(line)).join("\n");
  writeFileSync(plannerPath, planner);

  const currentManifest = JSON.parse(readFileSync(CURRENT_MANIFEST, "utf8"));
  const baselineManifest = {
    ...currentManifest,
    reconstructedBaseline: "由目前 manifest 過濾至變更前 9 個 articleKey；只用於 A/C 組對照，不冒充封存原檔。",
    laws: currentManifest.laws.filter(law => ORIGINAL_LAW_NAMES.has(law.lawName)),
    articles: currentManifest.articles.filter(article => ORIGINAL_ARTICLE_KEYS.has(article.articleKey)),
    summary: {
      ...currentManifest.summary,
      verifiedArticles: 9,
      laws: 2,
      snapshots: 16,
      outboundRequests: 16
    }
  };
  if (baselineManifest.articles.length !== 9 || baselineManifest.laws.length !== 2)
    throw new Error("Baseline manifest reconstruction failed.");
  const baselineManifestPath = join(temp, "manifest-baseline.json");
  writeFileSync(baselineManifestPath, JSON.stringify(baselineManifest, null, 2));

  run("dotnet", ["build", "tools/Judicial3.UiHarness/Judicial3.UiHarness.csproj", "-c", "Release", "--nologo"], join(OUTPUT, "build-current.log"));
  const baselineProject = join(temp, "tools", "Judicial3.UiHarness", "Judicial3.UiHarness.csproj");
  run("dotnet", ["build", baselineProject, "-c", "Release", "--nologo"], join(OUTPUT, "build-baseline.log"));

  const variants = {
    A: { project: baselineProject, manifest: baselineManifestPath },
    B: { project: baselineProject, manifest: CURRENT_MANIFEST },
    C: { project: join(PRODUCT, "tools", "Judicial3.UiHarness", "Judicial3.UiHarness.csproj"), manifest: baselineManifestPath },
    H: { project: join(PRODUCT, "tools", "Judicial3.UiHarness", "Judicial3.UiHarness.csproj"), manifest: CURRENT_MANIFEST }
  };
  const groups = {};
  for (const [group, variant] of Object.entries(variants)) {
    const runs = [];
    for (let repetition = 1; repetition <= 3; repetition++) {
      const directory = join(OUTPUT, group, `run${repetition}`);
      mkdirSync(directory, { recursive: true });
      const log = run("dotnet", ["run", "--project", variant.project, "-c", "Release", "--no-build", "--",
        "--loop4-eval", "--input", CASES, "--manifest", variant.manifest,
        "--output-dir", directory, "--group", group, "--repetition", String(repetition)
      ], join(OUTPUT, group, `run${repetition}.log`));
      const result = JSON.parse(readFileSync(join(directory, "evaluation.json"), "utf8"));
      if (result.independentVeto) throw new Error(`Independent veto in ${group} run ${repetition}`);
      runs.push(result);
    }
    const baselineHashes = runs[0].cases.map(testCase => testCase.rawOutputSha256).join("|");
    const stable = runs.every(run => run.cases.map(testCase => testCase.rawOutputSha256).join("|") === baselineHashes);
    groups[group] = {
      meanTotal: runs.reduce((sum, run) => sum + run.meanTotal, 0) / runs.length,
      minTotal: Math.min(...runs.map(run => run.meanTotal)),
      maxTotal: Math.max(...runs.map(run => run.meanTotal)),
      stableAcrossThreeRuns: stable,
      cases: runs[0].cases.map(testCase => ({ caseId: testCase.caseId, total: testCase.scores.total, error: testCase.error }))
    };
  }

  const summary = {
    schema: "judicial3-loop4-ablation-summary/v1",
    evaluationStatus: "ENGINEERING_CONTRACT_NOT_LEGAL_REVIEW",
    methodology: "2x2：A 原始目錄/原始法源；B 原始目錄/擴充法源；C 擴充目錄/原始法源；H 擴充目錄/擴充法源。每組重跑 3 次。",
    baselineReconstruction: "A/B 使用暫存目錄重建變更前 4 個 catalog 與原候選；A/C 使用從目前 manifest 過濾出的 9 個原始 articleKey。重建規則保存於 run-ablation.mjs，非舊 commit 實測。",
    deterministic: true,
    statisticalSignificance: "NOT_CLAIMED",
    apiCost: 0,
    inputSha256: createHash("sha256").update(readFileSync(CASES)).digest("hex"),
    groups,
    comparisons: {
      sourceEffectBMinusA: groups.B.meanTotal - groups.A.meanTotal,
      catalogEffectCMinusA: groups.C.meanTotal - groups.A.meanTotal,
      combinedEffectHMinusA: groups.H.meanTotal - groups.A.meanTotal
    }
  };
  writeFileSync(join(OUTPUT, "ABLATION_SUMMARY.json"), JSON.stringify(summary, null, 2));

  const table = Object.entries(groups).map(([group, data]) =>
    `| ${group} | ${data.meanTotal.toFixed(4)} | ${data.minTotal.toFixed(4)}–${data.maxTotal.toFixed(4)} | ${data.stableAcrossThreeRuns ? "是" : "否"} |`
  ).join("\n");
  const markdown = `# SKILL_BENCHMARK.md — Loop 4 工程契約消融結果\n\n**狀態**：ENGINEERING_CONTRACT_NOT_LEGAL_REVIEW。此分數只衡量固定合成案件的工程覆蓋，不是人工法律正確性評分，不作統計顯著性宣稱。A/B 目錄與 A/C manifest 為暫存重建，方法見 \`evaluation/loop4/run-ablation.mjs\`。\n\n| 組別 | 三次平均 | 範圍 | 原始輸出雜湊一致 |\n|---|---:|---:|---|\n${table}\n\n| 比較 | 分數差異 |\n|---|---:|\n| B−A（法源擴充） | ${summary.comparisons.sourceEffectBMinusA.toFixed(4)} |\n| C−A（案類擴充） | ${summary.comparisons.catalogEffectCMinusA.toFixed(4)} |\n| H−A（合併） | ${summary.comparisons.combinedEffectHMinusA.toFixed(4)} |\n\n## 重現\n\n\`\`\`bash\nnode evaluation/loop4/run-ablation.mjs --output <輸出目錄>\n\`\`\`\n\n每組每次的 \`evaluation.json\` 保存模型、版本、輸入／法源／組件雜湊、耗時、原始輸出雜湊與逐案分數；\`raw-TEST-*.json\` 保存完整原始輸出。deterministic analyzer 不呼叫 AI，API 成本與 token 為 0／不適用。\n\n## 限制\n\n- 不是黃金案例法律審查；LEGAL_REVIEW 仍 PENDING。\n- 未隔離量測核心爭點 UI、反向複核或實際 LLM 品質。\n- 樣本為固定合成案件，不能外推實務正確率。\n`;
  writeFileSync(join(JUDICIAL, "docs/audit/root-diagnosis/SKILL_BENCHMARK.md"), markdown);
  console.log(JSON.stringify(summary.comparisons));
  console.log(`Results: ${OUTPUT}`);
} finally {
  rmSync(temp, { recursive: true, force: true });
}
