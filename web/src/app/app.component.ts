import { Component, OnInit } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { DeskApi } from './desk-api.service';
import { Branding, DrafterStatus, money as formatMoney, Versions } from './models';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.component.html',
  styleUrl: './app.component.css'
})
export class AppComponent implements OnInit {
  branding: Branding | null = null;
  versions: Versions | null = null;
  drafter: DrafterStatus | null = null;
  offline = false;

  constructor(private readonly api: DeskApi) {}

  ngOnInit(): void {
    this.api.branding().subscribe({
      next: (branding) => {
        this.branding = branding;
        document.title = branding.name;
      },
      error: () => {
        this.offline = true;
      }
    });
    this.api.versions().subscribe({
      next: (versions) => {
        this.versions = versions;
      }
    });
    this.api.drafter().subscribe({
      next: (drafter) => {
        this.drafter = drafter;
      }
    });
  }

  money(value: number | null | undefined): string {
    return formatMoney(value);
  }
}
