import { test } from 'node:test';
import assert from 'node:assert/strict';
import { checkElementAnalysis } from './analysis-contract.mjs';
import { mkdtempSync, writeFileSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { createHash } from 'node:crypto';
import { fileURLToPath } from 'node:url';
import { execFileSync } from 'node:child_process';

const input = '甲保留匯款明細。';
const draft = () => ({ requiresHumanReview: true, candidates: [{ offense: '候選', status: 'unknown', elements: [{ element: '事實', status: 'Satisfied', inference: 'ConfirmedFact', support: '明細', against: '', basisQuotes: ['匯款明細'] }] }], evidenceGaps: [{ category: 'ObjectiveTrace', text: '核對明細' }] });

test('accepts a valid element-level analysis', () => {
  const result = checkElementAnalysis(JSON.stringify(draft()), input);
  assert.deepEqual(result.structure, []);
  assert.deepEqual(result.content, []);
});

test('rejects fabricated evidence and missing required quotes', () => {
  const value = draft();
  value.candidates[0].elements[0].basisQuotes = ['不存在'];
  assert.notEqual(checkElementAnalysis(JSON.stringify(value), input).content.length, 0);
  value.candidates[0].elements[0].basisQuotes = [];
  assert.notEqual(checkElementAnalysis(JSON.stringify(value), input).content.length, 0);
});

test('rejects invalid element and gap classifications', () => {
  const value = draft();
  value.candidates[0].elements[0].status = 'Maybe';
  value.evidenceGaps[0].category = 'Unknown';
  assert.notEqual(checkElementAnalysis(JSON.stringify(value), input).content.length, 0);
});

test('offline runner validates element quotes against the approved GC-01 input', () => {
  const dir = mkdtempSync(join(tmpdir(), 'judicial3-eval-'));
  try {
    const value = draft();
    value.candidates[0].elements[0].basisQuotes = ['商品始終未寄出'];
    writeFileSync(join(dir, 'GC-01-r0.raw.json'), JSON.stringify(value));
    const runner = fileURLToPath(new URL('./run.mjs', import.meta.url));
    const args = [runner, '--task', 'analysis', '--reanalyze', dir, '--cases', 'GC-01', '--analysis-contract'];
    execFileSync(process.execPath, [...args, 'candidate-v1']);
    const summary = JSON.parse(readFileSync(join(dir, 'summary.reanalyzed.json'), 'utf8'));
    assert.equal(summary.contractSource, 'flag');
    assert.equal(summary.contractUnverified, true);
    assert.equal(summary.identityUnverified, true);
    assert.equal(summary.promptSource.sha256, null);
    assert.equal(summary.promptSource.path, null);
    assert.equal(summary.promptSource.armUnverified, true);
    let result = JSON.parse(readFileSync(join(dir, 'GC-01.result.reanalyzed.json'), 'utf8'));
    assert.equal(result.validRuns, 0);
    execFileSync(process.execPath, [...args, 'element-v2']);
    result = JSON.parse(readFileSync(join(dir, 'GC-01.result.reanalyzed.json'), 'utf8'));
    assert.equal(result.validRuns, 1);
    assert.equal(result.deliverableAggregate, null);
    writeFileSync(join(dir, 'GC-01-r1.raw.json'), JSON.stringify(value));
    writeFileSync(join(dir, 'GC-01-r2.raw.json'), JSON.stringify(value));
    execFileSync(process.execPath, [...args, 'element-v2']);
    result = JSON.parse(readFileSync(join(dir, 'GC-01.result.reanalyzed.json'), 'utf8'));
    assert.equal(result.validRuns, 3);
    assert.equal(result.deliverableAggregate.setConsistency.observedRuns, 3);
    writeFileSync(join(dir, 'GC-01-r1.raw.json'), JSON.stringify({}));
    writeFileSync(join(dir, 'GC-01-r2.raw.json'), JSON.stringify({}));
    value.candidates[0].elements[0].basisQuotes = ['不存在的證據'];
    writeFileSync(join(dir, 'GC-01-r0.raw.json'), JSON.stringify(value));
    execFileSync(process.execPath, [...args, 'element-v2']);
    result = JSON.parse(readFileSync(join(dir, 'GC-01.result.reanalyzed.json'), 'utf8'));
    assert.equal(result.validRuns, 0);
    assert.equal(result.contentFailures, 1);
    assert.equal(result.deliverableAggregate, null);
    execFileSync(process.execPath, [runner, '--task', 'questions', '--reanalyze', dir, '--cases', 'GC-01']);
    const questionsSummary = JSON.parse(readFileSync(join(dir, 'summary.reanalyzed.json'), 'utf8'));
    assert.equal(questionsSummary.promptSource.sha256, null);
    assert.equal(questionsSummary.promptSource.armUnverified, true);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('offline reanalysis retains recorded provider failures without raw output', () => {
  const dir = mkdtempSync(join(tmpdir(), 'judicial3-reanalysis-'));
  try {
    const value = draft();
    value.candidates[0].elements[0].basisQuotes = ['商品始終未寄出'];
    writeFileSync(join(dir, 'GC-01-r1.raw.json'), JSON.stringify(value));
    writeFileSync(join(dir, 'summary.json'), JSON.stringify({
      analysisContract: 'element-v2',
      provider: 'fixture-provider', model: 'fixture-model',
      promptSource: { arm: 'product', path: 'historical-prompt.txt', sha256: 'a'.repeat(64), renderedSha256: 'b'.repeat(64) },
      results: [{ caseId: 'GC-01', attemptsDetail: [
        { attempt: 0, apiError: 'empty content', rawFile: null, latencyMs: 25 },
        { attempt: 1, apiError: null, rawFile: 'GC-01-r1.raw.json' },
      ] }],
    }));
    const runner = fileURLToPath(new URL('./run.mjs', import.meta.url));
    execFileSync(process.execPath, [runner, '--task', 'analysis', '--reanalyze', dir, '--cases', 'GC-01', '--analysis-contract', 'element-v2']);
    const summary = JSON.parse(readFileSync(join(dir, 'summary.reanalyzed.json'), 'utf8'));
    assert.equal(summary.promptSource.sha256, 'a'.repeat(64));
    assert.equal(summary.promptSource.renderedSha256, 'b'.repeat(64));
    assert.equal(summary.promptSource.path, 'historical-prompt.txt');
    assert.equal(summary.promptSource.armUnverified, false);
    assert.equal(summary.identityUnverified, false);
    execFileSync(process.execPath, [runner, '--task', 'analysis', '--reanalyze', dir, '--cases', 'GC-01', '--model-label', 'different-model']);
    const relabeled = JSON.parse(readFileSync(join(dir, 'summary.reanalyzed.json'), 'utf8'));
    assert.equal(relabeled.identityUnverified, true);
    const result = JSON.parse(readFileSync(join(dir, 'GC-01.result.reanalyzed.json'), 'utf8'));
    assert.equal(result.attempts, 2);
    assert.equal(result.validRuns, 1);
    assert.equal(result.apiFailures, 1);
    assert.equal(summary.reanalysis.rawOutputsReaggregated, 1);
    assert.equal(summary.rawProvenanceUnverified, true);
    assert.equal(summary.taskUnverified, true);
    assert.equal(result.attemptsDetail[0].apiError, 'empty content');
    assert.equal(result.attemptsDetail[1].rawFile, 'GC-01-r1.raw.json');
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('reanalysis rejects changed raw provenance and wrong task as decision evidence', () => {
  const dir = mkdtempSync(join(tmpdir(), 'judicial3-raw-identity-'));
  try {
    const raw = JSON.stringify(draft());
    const hash = createHash('sha256').update(raw).digest('hex');
    const runner = fileURLToPath(new URL('./run.mjs', import.meta.url));
    writeFileSync(join(dir, 'GC-01-r0.raw.json'), raw);
    writeFileSync(join(dir, 'summary.json'), JSON.stringify({
      task: 'analysis', provider: 'fixture', model: 'fixture', analysisContract: 'element-v2',
      promptSource: { arm: 'product', sha256: 'a'.repeat(64), renderedSha256: 'b'.repeat(64) },
      results: [{ caseId: 'GC-01', attemptsDetail: [{ attempt: 0, rawFile: 'GC-01-r0.raw.json', outputSha: hash }] }],
    }));
    execFileSync(process.execPath, [runner, '--task', 'analysis', '--reanalyze', dir, '--cases', 'GC-01']);
    let summary = JSON.parse(readFileSync(join(dir, 'summary.reanalyzed.json'), 'utf8'));
    assert.equal(summary.rawProvenanceUnverified, false);
    assert.equal(summary.taskUnverified, false);
    writeFileSync(join(dir, 'GC-01-r0.raw.json'), JSON.stringify({ ...draft(), altered: true }));
    execFileSync(process.execPath, [runner, '--task', 'analysis', '--reanalyze', dir, '--cases', 'GC-01']);
    summary = JSON.parse(readFileSync(join(dir, 'summary.reanalyzed.json'), 'utf8'));
    assert.equal(summary.rawProvenanceUnverified, true);
    execFileSync(process.execPath, [runner, '--task', 'questions', '--reanalyze', dir, '--cases', 'GC-01']);
    summary = JSON.parse(readFileSync(join(dir, 'summary.reanalyzed.json'), 'utf8'));
    assert.equal(summary.taskUnverified, true);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('reanalysis retains the original contract across previous reanalysis', () => {
  const dir = mkdtempSync(join(tmpdir(), 'judicial3-contract-chain-'));
  try {
    writeFileSync(join(dir, 'summary.json'), JSON.stringify({
      provider: 'fixture', model: 'fixture', analysisContract: 'element-v2',
      contractUnverified: false, identityUnverified: false,
      promptSource: { arm: 'product', sha256: 'a'.repeat(64), renderedSha256: 'b'.repeat(64), armUnverified: false },
      reanalysis: { recordedContract: 'candidate-v1' }, results: [],
    }));
    const runner = fileURLToPath(new URL('./run.mjs', import.meta.url));
    execFileSync(process.execPath, [runner, '--task', 'analysis', '--reanalyze', dir, '--cases', 'GC-01']);
    const summary = JSON.parse(readFileSync(join(dir, 'summary.reanalyzed.json'), 'utf8'));
    assert.equal(summary.analysisContract, 'element-v2');
    assert.equal(summary.reanalysis.recordedContract, 'candidate-v1');
    assert.equal(summary.contractUnverified, false);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

test('lock gate rejects evidence without three contract-valid outputs per case', () => {
  const dir = mkdtempSync(join(tmpdir(), 'judicial3-lock-'));
  try {
    const file = join(dir, 'summary.json');
    const gate = fileURLToPath(new URL('./lock-check.mjs', import.meta.url));
    const evidence = { task: 'analysis', provider: 'fixture', model: 'fixture', identityUnverified: false, taskUnverified: false, rawProvenanceUnverified: false,
      promptSource: { armUnverified: false, sha256: 'a'.repeat(64), renderedSha256: 'b'.repeat(64) }, analysisContract: 'element-v2',
      contractUnverified: false, sampling: { tag: 'MULTI_SAMPLE', repeatsRequested: 3, minRepeatsRequired: 3, caseFilter: [] },
      results: [{ caseId: 'GC-01', attempts: 3, validRuns: 2 }] };
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.results[0].validRuns = 3;
    writeFileSync(file, JSON.stringify(evidence));
    execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']);
    evidence.contractUnverified = true;
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.contractUnverified = false;
    evidence.promptSource.armUnverified = true;
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.promptSource.armUnverified = false;
    evidence.task = 'analysis';
    evidence.analysisContract = 'element-v2';
    delete evidence.contractUnverified;
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.contractUnverified = false;
    writeFileSync(file, JSON.stringify(evidence));
    execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']);
    evidence.identityUnverified = true;
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.identityUnverified = false;
    evidence.rawProvenanceUnverified = true;
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.rawProvenanceUnverified = false;
    evidence.taskUnverified = true;
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.taskUnverified = false;
    evidence.promptSource.sha256 = null;
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.promptSource.sha256 = 'a'.repeat(64);
    evidence.promptSource.renderedSha256 = null;
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.promptSource.renderedSha256 = 'b'.repeat(64);
    evidence.task = 'stability';
    delete evidence.contractUnverified;
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.contractUnverified = false;
    evidence.task = undefined;
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.task = 'analysis';
    evidence.sampling.minRepeatsRequired = 'invalid';
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.sampling.minRepeatsRequired = 3;
    evidence.sampling.repeatsRequested = 'invalid';
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.sampling.repeatsRequested = 3;
    evidence.results[0].attempts = 'invalid';
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
    evidence.results[0].attempts = 3;
    evidence.results[0].validRuns = 4;
    writeFileSync(file, JSON.stringify(evidence));
    assert.throws(() => execFileSync(process.execPath, [gate, '--evidence', file, '--quiet']));
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});
