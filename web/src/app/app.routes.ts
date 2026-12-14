import { Routes } from '@angular/router';
import { QueueComponent } from './queue.component';
import { CaseComponent } from './case.component';
import { GovernanceComponent } from './governance.component';
import { EvalComponent } from './eval.component';
import { ComparisonComponent } from './comparison.component';
import { VersionsComponent } from './versions.component';
import { AboutComponent } from './about.component';

export const routes: Routes = [
  { path: '', component: QueueComponent },
  { path: 'cases/:id', component: CaseComponent },
  { path: 'governance', component: GovernanceComponent },
  { path: 'eval', component: EvalComponent },
  { path: 'comparison', component: ComparisonComponent },
  { path: 'versions', component: VersionsComponent },
  { path: 'about', component: AboutComponent },
  { path: '**', redirectTo: '' }
];
