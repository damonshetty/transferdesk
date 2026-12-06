import { Component, OnInit } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { DeskApi } from './desk-api.service';
import { Scorecard } from './models';

interface ConfusionCell {
  labelled: string;
  predicted: string;
  count: number;
}

@Component({
  selector: 'app-eval',
  imports: [DecimalPipe],
  templateUrl: './eval.component.html'
})
export class EvalComponent implements OnInit {
  card: Scorecard | null = null;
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
