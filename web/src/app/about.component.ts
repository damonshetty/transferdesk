import { Component, OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DeskApi } from './desk-api.service';
import { blocksFromMarkdown, DocBlock } from './models';

@Component({
  selector: 'app-about',
  imports: [RouterLink],
  templateUrl: './about.component.html'
})
export class AboutComponent implements OnInit {
  modelCard: DocBlock[] | null = null;
  risks: DocBlock[] | null = null;
  error = '';

  constructor(private readonly api: DeskApi) {}

  ngOnInit(): void {
    this.api.document('model-card').subscribe({
      next: (text) => {
        this.modelCard = blocksFromMarkdown(text);
      },
      error: () => {
        this.error = 'The model card could not be loaded.';
      }
    });
    this.api.document('risk-register').subscribe({
      next: (text) => {
        this.risks = blocksFromMarkdown(text);
      },
      error: () => {
        this.error = 'The risk register could not be loaded.';
      }
    });
  }
}
