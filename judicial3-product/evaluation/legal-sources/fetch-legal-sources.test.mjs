import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const HERE = dirname(fileURLToPath(import.meta.url));
const source = readFileSync(join(HERE, "fetch-legal-sources.mjs"), "utf-8");
const withoutEntrypoint = source
  .replace("const HERE = dirname(fileURLToPath(import.meta.url));", `const HERE = ${JSON.stringify(HERE)};`)
  .replace(/main\(\)\.catch\([\s\S]*$/u, "");
const moduleUrl = `data:text/javascript;base64,${Buffer.from(`${withoutEntrypoint}\nexport { parseAllArticles, parseSingleArticle, parseHistoryRecords, recordArticleTokens };\n`).toString("base64")}`;
const { parseAllArticles, parseSingleArticle, parseHistoryRecords, recordArticleTokens } = await import(moduleUrl);
const raw = (name) => readFileSync(join(HERE, "raw", name), "utf-8");

test("LawAll preserves an article that has an attachment icon", () => {
  const all = parseAllArticles(raw("law-C0000008-lawAll.html"));
  const single = parseSingleArticle(raw("law-C0000008-LawSingle-2.html"));
  assert.ok(single);
  assert.deepEqual(all.get("2"), single.paragraphs);
});

test("Child sexual-exploitation history retains the latest amendment and touched articles", () => {
  const records = parseHistoryRecords(raw("law-D0050023-lawHistory.html"));
  const latest = records.at(-1);
  assert.equal(latest.recordNo, 12, JSON.stringify(records.map((record) => ({ no: record.recordNo, text: record.text.slice(0, 120) }))));
  assert.equal(latest.announcedDate.iso, "2024-08-07");
  const tokens = recordArticleTokens(latest.text);
  for (const article of ["2", "36", "39"]) assert.ok(tokens.tokens.has(article), latest.text);
});

test("LawAll and history regressions stay parseable across the current snapshot set", () => {
  for (const pcode of ["C0000001", "C0000008", "C0010001", "D0050023", "D0050071", "D0080047", "C0000013", "G0380131", "K0040013"]) {
    assert.ok(parseAllArticles(raw(`law-${pcode}-lawAll.html`)).size > 0, pcode);
    assert.ok(parseHistoryRecords(raw(`law-${pcode}-lawHistory.html`)).length > 0, pcode);
  }
});

test("Regenerated manifest has complete LawAll checks and child amendment versions", () => {
  const manifest = JSON.parse(readFileSync(join(HERE, "manifest.json"), "utf-8"));
  assert.equal(manifest.articles.length, 100);
  assert.ok(manifest.articles.every((article) => article.crossCheck.textMatchesLawAll === true));
  const children = manifest.articles.filter((article) => article.pcode === "D0050023");
  assert.equal(children.length, 8);
  assert.ok(children.every((article) => article.version?.amendmentAnnouncedDateISO));
});
