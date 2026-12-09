import { Component, OnInit } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { DeskApi } from './desk-api.service';
import { DraftComparison, ProviderScore, Scorecard } from './models';

interface ConfusionCell {
  labelled: string;
  predicted: string;
  count: number;
}

@Component({
  selector: 'app-eval',
  imports: [DecimalPipe, RouterLink],
  templateUrl: './eval.component.html'
})
export class EvalComponent implements OnInit {
  card: Scorecard | null = null;
  drafts: DraftComparison | null = null;
  draftError = '';
  error = '';

  constructor(private readonly api: DeskApi) {}

  ngOnInit(): void {
    this.api.scorecard().subscribe({
      next: (card) => {
        this.card = card;
      },
      error: () => {
        this.error = 'The scorecard is not ready yet.';
      }
    });
    this.api.draftEval().subscribe({
      next: (drafts) => {
        this.drafts = drafts;
      },
      error: () => {
        this.draftError = 'The draft scorecard is not ready yet.';
      }
    });
  }

  get draftRows(): ProviderScore[] {
    if (!this.drafts) return [];
    return [this.drafts.template, this.drafts.ollama, this.drafts.azureOpenAI, this.drafts.seededChallenger];
  }

  cell(row: ProviderScore, value: number | null): string {
    if (!row.ran) return 'not run';
    return value === null || value === undefined ? 'not run' : String(value);
  }

  pair(row: ProviderScore, left: number | null, right: number | null): string {
    if (!row.ran || left === null || right === null) return 'not run';
    return `${left} of ${right}`;
  }

  latency(row: ProviderScore): string {
    if (!row.ran || row.medianLatencyMs === null) return 'not run';
    return `${row.medianLatencyMs.toFixed(2)} ms`;
  }

  beats(row: ProviderScore): string {
    if (row.provider === 'Template') return 'baseline';
    if (!row.ran || row.beatsTemplate === null) return 'not run';
    return row.beatsTemplate ? 'yes' : 'no';
  }

  get mistakes(): ConfusionCell[] {
    const cells = this.card?.confusion ?? [];
    return cells.filter((cell) => cell.count > 0 && cell.labelled !== cell.predicted);
  }

  reasonLabel(reason: string): string {
    const labels: Record<string, string> = {
      MissingOrInvalidId: 'Missing or invalid identifier',
      CedingSchemeNotResponding: 'Ceding scheme not responding',
      UnitClassMappingNotFound: 'Unit-class mapping not found',
      ResidualCash: 'Residual cash',
      StaleAddress: 'Stale address',
      DuplicateRequest: 'Duplicate request',
      PartialTransferReceived: 'Partial transfer received'
    };
    return labels[reason] ?? reason;
  }
}
