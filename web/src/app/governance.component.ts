import { Component, OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DeskApi } from './desk-api.service';
import { GovernanceEntry } from './models';

@Component({
  selector: 'app-governance',
  imports: [RouterLink],
  templateUrl: './governance.component.html'
})
export class GovernanceComponent implements OnInit {
  rows: GovernanceEntry[] | null = null;
  error = '';
  openId: number | null = null;

  constructor(private readonly api: DeskApi) {}

  ngOnInit(): void {
    this.api.governance().subscribe({
      next: (rows) => {
        this.rows = rows;
      },
      error: () => {
        this.error = 'The governance log could not be loaded.';
      }
    });
  }

  toggle(id: number): void {
    this.openId = this.openId === id ? null : id;
  }
}
