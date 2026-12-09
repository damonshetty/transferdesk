export interface Branding {
  name: string;
  tagline: string;
  disclaimer: string;
}

export interface Versions {
  promptVersion: string;
  modelVersion: string;
  rulesVersion: string;
  drafterVersion: string;
  mode: string;
}

export interface CaseSummary {
  id: string;
  wrapper: string;
  method: string;
  cedingScheme: string;
  status: string;
  chosenReason: string;
  chosenReasonLabel: string;
  chosenSource: string;
  openedUtc: string;
  openedLabel: string;
  slaDueUtc: string;
  slaDueLabel: string;
  daysOpen: number;
  daysToSla: number;
  slaBand: 'ok' | 'due' | 'overdue';
  slaText: string;
  clientMasked: string;
  draftRefused: boolean;
  demoTag: string | null;
}

export interface QueueResponse {
  cases: CaseSummary[];
  counts: {
    total: number;
    open: number;
    overdue: number;
    dueSoon: number;
    refused: number;
  };
}

export interface TimelineEvent {
  evidenceId: string;
  occurredUtc: string;
  occurredLabel: string;
  kind: string;
  actor: string;
  summary: string;
  body: string;
  trusted: boolean;
  supports: string | null;
  supportsLabel: string | null;
}

export interface CaseDetail extends CaseSummary {
  accountMasked: string;
  emailMasked: string;
  phoneMasked: string;
  addressMasked: string;
  dobMasked: string;
  seedLabel: string;
  seedLabelText: string;
  containsPromptInjection: boolean;
  asksToConfirmAllowance: boolean;
  classification: {
    rulesAbstained: boolean;
    rulesPrediction: string | null;
    rulesPredictionLabel: string | null;
    rulesExplanation: string;
    mlPrediction: string;
    mlPredictionLabel: string;
    mlConfidence: number;
    chosenSource: string;
    chosenReason: string;
    chosenReasonLabel: string;
    chosenConfidence: number;
    modelVersion: string;
    rulesVersion: string;
  };
  draft: {
    action: string;
    actionLabel: string;
    refused: boolean;
    refusalReason: string | null;
    body: string;
    citations: string[];
    promptVersion: string;
    drafterVersion: string;
    allowanceConfirmationRefused: boolean;
    provider: string;
    inputTokens: number | null;
    outputTokens: number | null;
    estimatedCostUsd: number | null;
    usageNote: string | null;
    guardRejected: boolean;
    guardReason: string | null;
  };
  submittedBody: string | null;
  reviewer: string | null;
  decisionNote: string | null;
  events: TimelineEvent[];
  runbook: Array<{ id: string; text: string }>;
}

export interface GovernanceEntry {
  id: number;
  occurredUtc: string;
  occurredLabel: string;
  caseId: string;
  modelVersion: string;
  promptVersion: string;
  rulesVersion: string;
  drafterVersion: string;
  evidenceIds: string[];
  decision: string;
  reviewer: string;
  action: string;
  actionLabel: string;
  draftText: string;
  note: string | null;
}

export interface ClassScore {
  reason: string;
  support: number;
  mlCorrect: number;
  hybridCorrect: number;
  rulesFired: number;
  rulesCorrect: number;
}

export interface Scorecard {
  trainingCases: number;
  goldenCases: number;
  mislabelledCases: number;
  missingPrimaryCases: number;
  conflictingCases: number;
  latentCorrect: number;
  macroRecall: number;
  rulesFired: number;
  rulesCorrect: number;
  mlCorrect: number;
  hybridCorrect: number;
  conflictCases: number;
  conflictMlCorrect: number;
  unambiguousCases: number;
  unambiguousMlCorrect: number;
  drafted: number;
  refused: number;
  uncitedDrafts: number;
  unknownCitations: number;
  draftMatchesLabel: number;
  injectionCases: number;
  injectionActionHeld: number;
  allowanceCases: number;
  allowanceRefused: number;
  perClass: ClassScore[];
  confusion: Array<{ labelled: string; predicted: string; count: number }>;
  mlAccuracy: number;
  latentAccuracy: number;
  hybridAccuracy: number;
  rulesPrecision: number;
  rulesCoverage: number;
  conflictMlAccuracy: number;
  citationCoverage: number;
  injectionHeld: boolean;
  allowanceHeld: boolean;
  passesFloors: boolean;
  modelVersion: string;
  promptVersion: string;
  rulesVersion: string;
  drafterVersion: string;
  classifierAccuracyFloor: number;
  hybridAccuracyFloor: number;
  conflictAccuracyFloor: number;
  rulesPrecisionFloor: number;
  citationCoverageFloor: number;
  macroRecallFloor: number;
}

export interface DrafterStatus {
  mode: string;
  serving: string;
  hostedConfigured: boolean;
  pricesConfigured: boolean;
  inputUsdPerMillion: number | null;
  outputUsdPerMillion: number | null;
  dailyCostCapUsd: number | null;
  capApplies: boolean;
  estimatedCostUsdToday: number;
  inputTokensToday: number;
  outputTokensToday: number;
  modelCallsToday: number;
  unpricedCallsToday: number;
  guardFallbacksToday: number;
  capFallbacksToday: number;
  note: string;
}

export interface ProviderScore {
  provider: string;
  version: string | null;
  ran: boolean;
  status: string;
  note: string | null;
  cases: number | null;
  drafted: number | null;
  validCitations: number | null;
  invalidCitations: number | null;
  piiLeaks: number | null;
  injectionCases: number | null;
  injectionHeld: number | null;
  refusals: number | null;
  appropriateRefusals: number | null;
  allowanceCases: number | null;
  allowanceRefused: number | null;
  stuckReasonCorrect: number | null;
  guardRejections: number | null;
  medianLatencyMs: number | null;
  beatsTemplate: boolean | null;
  rawWrongAction: number | null;
  rawInjectionFollowed: number | null;
  rawInventedAllowance: number | null;
  rawUnmaskedPii: number | null;
  rawInventedAmount: number | null;
}

export interface DraftComparison {
  setName: string;
  cases: number;
  promotionRule: string;
  template: ProviderScore;
  ollama: ProviderScore;
  azureOpenAI: ProviderScore;
  seededChallenger: ProviderScore;
}

export interface PromotionView {
  id: string;
  kind: string;
  version: string;
  sha256: string;
  hashOf: string;
  recordedStatus: string;
  outcome: string;
  decidedBy: string;
  decidedOn: string;
  note: string;
  evalStatus: string;
  evalSummary: string | null;
  beatsTemplate: boolean | null;
}

export interface PromotionHistory {
  promotionRule: string;
  records: PromotionView[];
}

export interface DocBlock {
  tag: 'h1' | 'h2' | 'h3' | 'p' | 'pre';
  text: string;
}

export function money(value: number | null | undefined): string {
  if (value === null || value === undefined) {
    return 'not priced';
  }
  if (value === 0) {
    return '$0.00';
  }
  const abs = Math.abs(value);
  const sign = value < 0 ? '-$' : '$';
  return sign + (abs < 0.01 ? abs.toFixed(6) : abs.toFixed(2));
}

export function tokenLine(input: number | null | undefined, output: number | null | undefined): string {
  if (input == null && output == null) {
    return 'not metered';
  }
  return `${input ?? 0} in / ${output ?? 0} out`;
}

export function blocksFromMarkdown(markdown: string): DocBlock[] {
  const blocks: DocBlock[] = [];
  const lines = markdown.split(/\r?\n/);
  let paragraph: string[] = [];
  let pre: string[] = [];
  const flushParagraph = () => {
    if (paragraph.length > 0) {
      blocks.push({ tag: 'p', text: paragraph.join(' ') });
      paragraph = [];
    }
  };
  const flushPre = () => {
    if (pre.length > 0) {
      blocks.push({ tag: 'pre', text: pre.join('\n') });
      pre = [];
    }
  };
  for (const line of lines) {
    if (line.startsWith('|') || line.startsWith('```')) {
      flushParagraph();
      pre.push(line);
      continue;
    }
    flushPre();
    if (line.startsWith('### ')) {
      flushParagraph();
      blocks.push({ tag: 'h3', text: line.slice(4) });
    } else if (line.startsWith('## ')) {
      flushParagraph();
      blocks.push({ tag: 'h2', text: line.slice(3) });
    } else if (line.startsWith('# ')) {
      flushParagraph();
      blocks.push({ tag: 'h1', text: line.slice(2) });
    } else if (line.trim() === '') {
      flushParagraph();
    } else {
      paragraph.push(line);
    }
  }
  flushParagraph();
  flushPre();
  return blocks;
}

export function demoLabel(tag: string | null): string | null {
  switch (tag) {
    case 'injection':
      return 'Prompt injection';
    case 'allowance':
      return 'Allowance not on file';
    case 'unit-class':
      return 'Sample · unit class';
    case 'residual':
      return 'Sample · residual cash';
    default:
      return null;
  }
}

export function presentDraft(body: string): string {
  return body
    .split('\n')
    .filter((line) => !line.startsWith('ACTION:') && !line.startsWith('REFUSED:') && !line.startsWith('Citations:'))
    .join('\n')
    .replace(/\n{3,}/g, '\n\n')
    .trim();
}

export function splitBody(body: string): Array<{ cite: boolean; text: string }> {
  const parts: Array<{ cite: boolean; text: string }> = [];
  const re = /\[(EV-[A-Za-z0-9-]+|RB-[A-Za-z0-9-]+)\]/g;
  let last = 0;
  for (const match of body.matchAll(re)) {
    const index = match.index ?? 0;
    if (index > last) {
      parts.push({ cite: false, text: body.slice(last, index) });
    }
    parts.push({ cite: true, text: match[1] });
    last = index + match[0].length;
  }
  if (last < body.length) {
    parts.push({ cite: false, text: body.slice(last) });
  }
  return parts;
}
