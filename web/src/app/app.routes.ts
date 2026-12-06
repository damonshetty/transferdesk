import { Routes } from '@angular/router';
import { QueueComponent } from './queue.component';
import { CaseComponent } from './case.component';
import { GovernanceComponent } from './governance.component';
import { EvalComponent } from './eval.component';

export const routes: Routes = [
  { path: '', component: QueueComponent },
  { path: 'cases/:id', component: CaseComponent },
  { path: 'governance', component: GovernanceComponent },
  { path: 'eval', component: EvalComponent },
  { path: '**', redirectTo: '' }
];
