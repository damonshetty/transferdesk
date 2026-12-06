import { Component, OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DeskApi } from './desk-api.service';
import { CaseSummary, demoLabel, QueueResponse } from './models';

@Component({
  selector: 'app-queue',
  imports: [RouterLink],
  templateUrl: './queue.component.html'
})
export class QueueComponent implements OnInit {
  data: QueueResponse | null = null;
  error = '';
  filter: 'all' | 'overdue' | 'due' | 'open' = 'all';

  constructor(private readonly api: DeskApi) {}

  ngOnInit(): void {
    this.api.queue().subscribe({
      next: (data) => {
        this.data = data;
      },
      error: () => {
        this.error = 'The case queue could not be loaded.';
      }
    });
  }

  get rows(): CaseSummary[] {
    const cases = this.data?.cases ?? [];
    if (this.filter === 'overdue') return cases.filter((item) => item.slaBand === 'overdue');
    if (this.filter === 'due') return cases.filter((item) => item.slaBand === 'due');
    if (this.filter === 'open') return cases.filter((item) => item.status === 'Open');
    return cases;
  }

  tag(value: string | null): string | null {
    return demoLabel(value);
  }

  setFilter(filter: 'all' | 'overdue' | 'due' | 'open'): void {
    this.filter = filter;
  }

  bar(row: CaseSummary): number {
    const used = Math.min(Math.max(row.daysOpen, 0), 15);
    return Math.round((used / 15) * 100);
  }
}
