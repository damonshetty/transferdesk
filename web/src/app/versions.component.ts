import { Component, OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DeskApi } from './desk-api.service';
import { PromotionHistory } from './models';

@Component({
  selector: 'app-versions',
  imports: [RouterLink],
  templateUrl: './versions.component.html'
})
export class VersionsComponent implements OnInit {
  history: PromotionHistory | null = null;
  error = '';

  constructor(private readonly api: DeskApi) {}

  ngOnInit(): void {
    this.api.history().subscribe({
      next: (history) => {
        this.history = history;
      },
      error: () => {
        this.error = 'The version history is not ready yet.';
      }
    });
  }
}
