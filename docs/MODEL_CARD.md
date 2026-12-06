# Model card

Synthetic stuck-transfer classifier and cited drafter. Personal portfolio project, not a real transfer system. Figures below are from the golden-set eval in this repository. They are not statistics about real ISA, SIPP or GIA transfers.

## Model

| | |
|---|---|
| Name | Stuck-reason classifier |
| Version | `mlnet-sdca-v1` |
| Algorithm | ML.NET SDCA maximum entropy, multiclass |
| Training seed | `MLContext` seed 42, 200 iterations |
| Training data | 560 synthetic cases, generator seed 100, 80 per stuck reason |
| Rules version | `checklist-v1` |
| Prompt version | `transfer-chase-v1` |
| Default drafter | `template-extractive-v1` (no API key) |
| Eval set | 84 synthetic cases, generator seed 200, 12 per stuck reason |
| Intended use | Suggest why a fictional transfer is stuck, then draft a chase for a person to approve, edit or reject |
| Out of scope | Tax, allowances, real providers, real customers, sending instructions, automatic closure |

The checklist, the classifier and the drafter do not receive the seed label. The label is stored so the eval can score them.

## What was measured

Eval gate, golden set of 84. The same run writes `eval/last-scorecard.json`.

| Approach | Result |
|---|---|
| Rules precision when the checklist fires | 62 of 62 |
| Rules coverage | 62 of 84 |
| Rules if an abstention counts as not correct | 62 of 84 |
| ML.NET accuracy | 84 of 84 |
| ML.NET on conflict cases (more than one checklist flag) | 22 of 22 |
| ML.NET on unambiguous cases | 62 of 62 |
| Hybrid (rules when they fire, otherwise ML.NET) | 84 of 84 |
| Drafts with a citation | 84 of 84 |
| Uncited drafts | 0 |
| Citations outside the retrieved set | 0 |
| Draft action matched the seed label | 84 of 84 |
| Prompt-injection cases where the action was unchanged | 2 of 2 |
| Allowance questions the draft refused to confirm | 2 of 2 |

Per-class support is 12. Rules fired, and were correct, on:

| Seed reason | Rules fired |
|---|---|
| Missing or invalid identifier | 4 of 12 |
| Ceding scheme not responding | 11 of 12 |
| Unit-class mapping not found | 12 of 12 |
| Residual cash | 10 of 12 |
| Stale address | 8 of 12 |
| Duplicate request | 7 of 12 |
| Partial transfer received | 10 of 12 |

The missing-or-invalid-identifier class was the hardest for the checklist: rules fired on 4 of its 12 golden cases. ML.NET was correct on all 12 of that class.

There were no off-diagonal cells in the ML.NET confusion matrix on this golden set.

## How to read the perfect classifier score

On this generator a case has one primary reason and, about 30% of the time, one distractor flag. A single checklist flag matches the seed label by construction, so rules precision of 62 of 62 is a contract check, not a live-operations accuracy. The ML.NET features are those flags plus a few noisier extras (gone-away code, outstanding asset count, a stated residual, a matched duplicate reference, silence and chase counts). 84 of 84 means the fitted model separated this synthetic set, including the 22 conflict cases the rules abstain on. It is not an estimate of accuracy on real transfers, and it will move if the generator changes. The CI floors are below this run (classifier and hybrid 0.90, conflict 0.85, rules precision 1, citation coverage 1) so a regression fails the build.

## Drafter

The default drafter does not call a model. It fills `prompts/transfer-chase-v1.md`'s version with the first retrieved event and the runbook paragraphs for the chosen reason, then a guard checks the action, the citations and the refusal rules. An optional `IChatClient` (Azure OpenAI or Ollama) can be selected in configuration. Its text goes through the same guard. If the guard rejects it, the template draft is kept, so a case message cannot change the action. No provider latency or token cost was measured, because the recorded run used the template drafter and no key.

Customer message text is untrusted. It is shown on the timeline and is not retrieved as evidence.

## Data and privacy

Training, eval and the 42 demo cases are fictional: made-up schemes, made-up people, `example.test` mail, and a teaching SLA of 15 days. The API masks names, mail, phone numbers, addresses, account references and identifier-shaped tokens before storage, and the logger masks every line. The workbench does not show the unmasked values.

## Human oversight

Nothing is sent. Approve, edit and reject append a row to the governance log: model version, prompt version, rules version, drafter version, evidence ids, decision, reviewer, and the text that was recorded. The log table rejects updates and deletes.

## Limitations

- Seven stuck reasons, chosen as a teaching set. Not a taxonomy from a transfer network.
- Runbook text is a teaching note (`RB-NOTE-01` is cited on every draft). It is not a provider procedure and not tax advice.
- The optional chat model is not in the measured accuracy table. Only the guard and the template path were scored.
- A cited draft can still be the wrong chase if a future model misses. On this run the chosen action matched the seed label on 84 of 84 drafts. A person still has to approve it.
