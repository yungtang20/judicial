export function checkElementAnalysis(draft, input) {
  const structure = [], content = [];
  let doc;
  try { doc = JSON.parse(draft); }
  catch { return { structure: ['invalid JSON'], content, doc: null }; }
  if (!doc || typeof doc !== 'object' || Array.isArray(doc))
    return { structure: ['root must be an object'], content, doc: null };
  if (doc.requiresHumanReview !== true) structure.push('requiresHumanReview != true');
  if (!Array.isArray(doc.candidates) || doc.candidates.length < 1 || doc.candidates.length > 4)
    structure.push('candidates must contain 1 to 4 entries');
  else for (const candidate of doc.candidates) {
    if (!candidate || typeof candidate !== 'object' || Array.isArray(candidate)) {
      structure.push('candidate must be an object');
      continue;
    }
    if (typeof candidate.offense !== 'string' || !candidate.offense.trim()) structure.push('candidate needs offense');
    if (!['true', 'false', 'unknown'].includes(candidate.status)) content.push('invalid candidate status');
    if (!Array.isArray(candidate.elements) || candidate.elements.length < 1 || candidate.elements.length > 8) {
      structure.push('elements must contain 1 to 8 entries');
      continue;
    }
    for (const element of candidate.elements) {
      if (!element || typeof element !== 'object' || Array.isArray(element)) {
        structure.push('element must be an object');
        continue;
      }
      if (typeof element.element !== 'string' || !element.element.trim()) structure.push('element needs name');
      if (!['Satisfied', 'NotSatisfied', 'Unknown', 'Disputed'].includes(element.status)) content.push('invalid element status');
      if (!['ConfirmedFact', 'AiInference', 'SourceMissing'].includes(element.inference)) content.push('invalid element inference');
      if (!Array.isArray(element.basisQuotes) || element.basisQuotes.length > 3) {
        structure.push('element basisQuotes must contain 0 to 3 entries');
        continue;
      }
      if (element.inference === 'ConfirmedFact' && element.status !== 'Unknown' && !element.basisQuotes.length)
        content.push('ConfirmedFact requires a quote');
      if (element.inference === 'SourceMissing' && element.basisQuotes.length)
        content.push('SourceMissing cannot contain quotes');
      for (const quote of element.basisQuotes) {
        if (typeof quote !== 'string') structure.push('basisQuote must be a string');
        else if (!quote || !input.includes(quote)) content.push('basisQuote is not a verbatim source fragment');
      }
    }
  }
  if (!Array.isArray(doc.evidenceGaps) || doc.evidenceGaps.length > 8) structure.push('invalid evidenceGaps');
  else for (const gap of doc.evidenceGaps) {
    if (!gap || typeof gap !== 'object' || Array.isArray(gap)) { structure.push('gap must be an object'); continue; }
    if (!['SubjectiveEvidence', 'ObjectiveTrace', 'ProcedureCheck'].includes(gap.category)) content.push('invalid gap category');
    if (typeof gap.text !== 'string' || !gap.text.trim()) structure.push('gap needs text');
  }
  return { structure, content, doc };
}
