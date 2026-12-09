import { DecimalPipe } from '@angular/common';
import { Component, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { DeskApi } from './desk-api.service';
import { CaseDetail, demoLabel, money, presentDraft, splitBody, tokenLine } from './models';

@Component({
  selector: 'app-case',
  imports: [RouterLink, FormsModule, DecimalPipe],
  templateUrl: './case.component.html'
})
export class CaseComponent implements OnInit {
  item: CaseDetail | null = null;
  error = '';
  reviewer = '';
  note = '';
  editing = false;
  edited = '';
  busy = false;
  formError = '';
  highlighted = '';

  constructor(
    private readonly api: DeskApi,
    private readonly route: ActivatedRoute
  ) {}

  ngOnInit(): void {
    if (typeof localStorage !== 'undefined') {
      this.reviewer = localStorage.getItem('desk-reviewer') ?? '';
    }
    this.route.paramMap.subscribe((params) => {
      const id = params.get('id');
      if (!id) return;
      this.load(id);
    });
  }

  get parts() {
    return splitBody(presentDraft(this.item?.draft.body ?? ''));
  }

  tag(): string | null {
    return demoLabel(this.item?.demoTag ?? null);
  }

  cost(value: number | null | undefined): string {
    return money(value);
  }

  tokens(): string {
    return tokenLine(this.item?.draft.inputTokens, this.item?.draft.outputTokens);
  }

  load(id: string): void {
    this.error = '';
    this.api.case(id).subscribe({
      next: (item) => {
        this.item = item;
        this.edited = item.draft.body;
      },
      error: () => {
        this.error = 'That case is not on the desk.';
      }
    });
  }

  focusCitation(id: string): void {
    this.highlighted = id;
    document.getElementById('ev-' + id)?.scrollIntoView({ behavior: 'smooth', block: 'center' });
  }

  approve(): void {
    this.submit('Approved');
  }

  reject(): void {
    if (!this.note.trim()) {
      this.formError = 'A rejection needs a note.';
      return;
    }
    this.submit('Rejected');
  }

  startEdit(): void {
    this.editing = true;
    this.edited = this.item?.draft.body ?? '';
    this.formError = '';
  }

  saveEdit(): void {
    if (!this.edited.trim()) {
      this.formError = 'The edited draft is empty.';
      return;
    }
    this.submit('Edited');
  }

  private submit(decision: string): void {
    if (!this.item) return;
    const reviewer = this.reviewer.trim();
    if (reviewer.length < 2) {
      this.formError = 'Enter your name as the reviewer.';
      return;
    }
    this.formError = '';
    this.busy = true;
    if (typeof localStorage !== 'undefined') {
      localStorage.setItem('desk-reviewer', reviewer);
    }
    this.api.decide(this.item.id, {
      decision,
      reviewer,
      note: this.note,
      editedBody: decision === 'Edited' ? this.edited : undefined
    }).subscribe({
      next: (item) => {
        this.item = item;
        this.busy = false;
        this.editing = false;
      },
      error: (err) => {
        this.busy = false;
        this.formError = err?.error?.error || 'The decision was not recorded.';
      }
    });
  }
}
