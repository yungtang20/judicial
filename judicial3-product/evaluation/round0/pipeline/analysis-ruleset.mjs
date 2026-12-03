// 案情分析 prompt 的單一事實來源（評測側載入器）。
//
// 規則文字只有一份：src/Judicial3.Ai/Rules/analysis-prompt.txt，產品端由 Judicial3.Ai 內嵌讀取
// （src/Judicial3.Ai/AnalysisRuleSet.cs）。本模組只是把同一檔案讀出來給評測管線使用，
// 因此不得在任何呼叫端另立第二份規則文字。
//
// 模板中的 {{INPUT_NOTE}} 是輸入來源說明：評測送案件來源原文，產品送已假名化文字。
//
// 規則臂（arm）：評測可以 --rules <arm> 選擇要評的 prompt 規則集。
//   product （預設）＝產品正式規則，即上開唯一事實來源；
//   baseline        ＝凍結的歷史基礎 prompt（只有規則 1–5），逐字等於 HEAD 版 run.mjs 內嵌文字，
//                     供「同一管線、同 provider/model/temperature」下的 A/B 對照；此檔不得修改。
import { readFileSync } from "node:fs";
import { createHash } from "node:crypto";
import { fileURLToPath } from "node:url";
import { dirname, join } from "node:path";

const pipelineDir = dirname(fileURLToPath(import.meta.url));

export const INPUT_NOTE_PLACEHOLDER = "{{INPUT_NOTE}}";
/** 產品端（已假名化輸入）使用的輸入說明，須與 AnalysisRuleSet.PseudonymizedInputNote 相同。 */
export const PSEUDONYMIZED_INPUT_NOTE = "輸入是已假名化的案件來源文字（人名已替換為 [P-XXX] 記號）。";
/** 評測端（案件來源原文）使用的輸入說明。 */
export const PLAIN_INPUT_NOTE = "輸入是案件來源文字。";

export const PRODUCT_ARM = "product";
export const BASELINE_ARM = "baseline";
export const DEFAULT_ARM = PRODUCT_ARM;

/** 共用規則模板檔案（與 C# 產品端內嵌的是同一個檔案）。 */
export const ANALYSIS_PROMPT_PATH = join(pipelineDir, "..", "..", "..", "src", "Judicial3.Ai", "Rules", "analysis-prompt.txt");
/** 凍結的 baseline 臂檔案（歷史基礎 prompt 原文）。 */
export const BASELINE_PROMPT_PATH = join(pipelineDir, "arms", "analysis-prompt.baseline.txt");
/** baseline 臂的凍結雜湊：等於 HEAD 版 run.mjs 內嵌 prompt，任何修改都必須被擋下。 */
export const BASELINE_PROMPT_SHA256 = "5b8bfd6699870de1233d539115ee56f69c5ef1061d35f78350c49cd3c04438b2";

function loadTemplate(file) {
  // 換行正規化：checkout 的 CRLF/LF 差異不得改變送出的 prompt 內容。
  return readFileSync(file, "utf-8").replace(/\r\n/g, "\n");
}

function defineArm(name, relPath, file, inputNote) {
  const template = loadTemplate(file);
  return {
    name,
    relPath,
    file,
    template,
    inputNote,
    sha256: createHash("sha256").update(template, "utf-8").digest("hex"),
  };
}

export const ANALYSIS_ARMS = {
  [PRODUCT_ARM]: defineArm(PRODUCT_ARM, "src/Judicial3.Ai/Rules/analysis-prompt.txt", ANALYSIS_PROMPT_PATH, PLAIN_INPUT_NOTE),
  [BASELINE_ARM]: defineArm(BASELINE_ARM, "evaluation/round0/pipeline/arms/analysis-prompt.baseline.txt", BASELINE_PROMPT_PATH, PLAIN_INPUT_NOTE),
};

if (ANALYSIS_ARMS[BASELINE_ARM].sha256 !== BASELINE_PROMPT_SHA256)
  throw new Error(
    `baseline 臂已被修改（sha256 ${ANALYSIS_ARMS[BASELINE_ARM].sha256} ≠ 凍結值 ${BASELINE_PROMPT_SHA256}）；`
    + `A/B 對照必須使用歷史原樣 prompt：${BASELINE_PROMPT_PATH}`);

export function resolveArm(name = DEFAULT_ARM) {
  const resolved = ANALYSIS_ARMS[name];
  if (!resolved) throw new Error(`未知的規則臂：${name}（可用：${Object.keys(ANALYSIS_ARMS).join(" | ")}）`);
  return resolved;
}

/** 指定臂的完整 prompt：含 {{INPUT_NOTE}} 者渲染輸入說明，凍結原文者直接使用。 */
export function armPrompt(name = DEFAULT_ARM) {
  const resolved = resolveArm(name);
  return resolved.template.includes(INPUT_NOTE_PLACEHOLDER)
    ? resolved.template.replaceAll(INPUT_NOTE_PLACEHOLDER, resolved.inputNote)
    : resolved.template;
}

/** 產品 arm 模板原文。 */
export const TEMPLATE = ANALYSIS_ARMS[PRODUCT_ARM].template;
if (!TEMPLATE.includes(INPUT_NOTE_PLACEHOLDER))
  throw new Error(`分析規則模板缺少 ${INPUT_NOTE_PLACEHOLDER}：${ANALYSIS_PROMPT_PATH}`);

/** 產品 arm 模板雜湊：可寫入 run 紀錄，證明該次評測與產品用的是同一份規則。 */
export const ANALYSIS_PROMPT_SHA256 = ANALYSIS_ARMS[PRODUCT_ARM].sha256;

/** 以指定輸入說明渲染產品 arm 模板。 */
export function renderAnalysisPrompt(inputNote) {
  return TEMPLATE.replaceAll(INPUT_NOTE_PLACEHOLDER, inputNote);
}

/** 評測預設分析 prompt（產品 arm＋案件來源原文）。 */
export const ANALYSIS_RULESET = renderAnalysisPrompt(PLAIN_INPUT_NOTE);
