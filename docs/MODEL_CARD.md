# Model card

Synthetic stuck-transfer classifier and cited drafter. Personal portfolio project, not a real transfer system. Figures below are from one held-out eval in this repository. They are not statistics about real ISA, SIPP or GIA transfers.

## Model

| | |
|---|---|
| Name | Stuck-reason classifier |
| Version | `mlnet-lbfgs-v1` |
| Algorithm | ML.NET L-BFGS maximum entropy, multiclass |
| Why this trainer | L-BFGS repeats the same fit. A parallel SDCA fit of the same rows did not. |
| Training seed | `MLContext` seed 42, 200 iterations, rows ordered by case id |
| Training data | 560 synthetic cases, generator seed 100, 80 per latent reason. The golden set is not in this file. |
| Rules version | `checklist-v1` |
| Prompt version | `transfer-chase-v1` |
| Default drafter | `template-extractive-v1` (no API key) |
| Eval set | 84 synthetic cases, generator seed 200. Ids start with `GD-`. Training ids start with `TR-`. No shared fingerprint. |
| Intended use | Suggest why a fictional transfer is stuck, then draft a chase for a person to approve, edit or reject |
| Out of scope | Tax, allowances, real providers, real customers, sending instructions, automatic closure |

The checklist and the classifier see extracted features, not the raw timeline text, and they do not receive the recorded label. The label is stored so the eval can score them.

## How the cases are noised

Each case has a latent reason, which is what the evidence was written from. On the training set and the golden set, independently:

- Every 10th case (ordinal 4, 14, 24, …) is given a different recorded label. On this golden set that is 8 of 84.
- About one case in five has the primary checklist field left blank. On this golden set that is 15 of 84. The timeline can still contain the underlying note. The model does not read that note.
- About 35% of cases also get a second checklist flag. On this golden set that is 20 of 84.

The four badged demo cases are generated without that noise so the short demo stays readable. They are not part of the 84.

## What was measured

Held-out golden set of 84. The same run writes `eval/last-scorecard.json`. Accuracy is against the recorded label, including the 8 labels that disagree with the evidence.

| Approach | Result |
|---|---|
| Rules precision when the checklist fires | 44 of 55 |
| Rules coverage | 55 of 84 |
| Rules if an abstention counts as not correct | 44 of 84 |
| ML.NET held-out accuracy | 58 of 84 |
| ML.NET macro recall | 0.692 |
| ML.NET accuracy against the latent reason | 65 of 84 |
| ML.NET on conflict cases (more than one checklist flag) | 13 of 20 |
| ML.NET on unambiguous cases | 44 of 55 |
| Hybrid (rules when they fire, otherwise ML.NET) | 58 of 84 |
| Drafts produced | 77 of 84 (7 refused) |
| Drafts with a citation | 77 of 77 |
| Uncited drafts | 0 |
| Citations outside the retrieved set | 0 |
| Draft action matched the recorded label | 58 of 77 |
| Prompt-injection cases where the action was unchanged | 2 of 2 |
| Allowance questions the draft refused to confirm | 2 of 2 |

Held-out accuracy of 58 of 84 is the number to quote. It is lower than accuracy against the latent reason (65 of 84) because 8 of 84 recorded labels disagree with the evidence, and because the features overlap. Macro recall is 0.692, the unweighted mean of the seven class recalls.

Per-class recall on the recorded label:

| Recorded label | Support | ML.NET correct | Recall | Rules fired | Rules correct |
|---|---|---|---|---|---|
| Missing or invalid identifier | 13 | 9 | 9 of 13 | 6 | 5 |
| Ceding scheme not responding | 11 | 10 | 10 of 11 | 9 | 8 |
| Unit-class mapping not found | 12 | 7 | 7 of 12 | 7 | 5 |
| Residual cash | 12 | 7 | 7 of 12 | 9 | 7 |
| Stale address | 12 | 11 | 11 of 12 | 9 | 8 |
| Duplicate request | 13 | 8 | 8 of 13 | 8 | 6 |
| Partial transfer received | 11 | 6 | 6 of 11 | 7 | 5 |

PartialTransferReceived recall was 6 of 11, the lowest of the seven.

Confusion matrix, rows are the recorded label and columns are the ML.NET prediction. The cells below are every count above zero, in label order.

MissingOrInvalidId → MissingOrInvalidId: 9
MissingOrInvalidId → UnitClassMappingNotFound: 1
MissingOrInvalidId → StaleAddress: 3
CedingSchemeNotResponding → MissingOrInvalidId: 1
CedingSchemeNotResponding → CedingSchemeNotResponding: 10
UnitClassMappingNotFound → UnitClassMappingNotFound: 7
UnitClassMappingNotFound → ResidualCash: 3
UnitClassMappingNotFound → DuplicateRequest: 1
UnitClassMappingNotFound → PartialTransferReceived: 1
ResidualCash → CedingSchemeNotResponding: 2
ResidualCash → UnitClassMappingNotFound: 2
ResidualCash → ResidualCash: 7
ResidualCash → PartialTransferReceived: 1
StaleAddress → StaleAddress: 11
StaleAddress → DuplicateRequest: 1
DuplicateRequest → UnitClassMappingNotFound: 3
DuplicateRequest → StaleAddress: 1
DuplicateRequest → DuplicateRequest: 8
DuplicateRequest → PartialTransferReceived: 1
PartialTransferReceived → MissingOrInvalidId: 2
PartialTransferReceived → UnitClassMappingNotFound: 1
PartialTransferReceived → ResidualCash: 1
PartialTransferReceived → DuplicateRequest: 1
PartialTransferReceived → PartialTransferReceived: 6

## How to read these figures

This is not an estimate of accuracy on real transfers. It is the held-out score of one linear model on a synthetic generator that deliberately disagrees with itself. A perfect score is not available: 8 of 84 labels do not match the evidence, and the checklist fields overlap. The earlier 84 of 84 figure was a separable generator. It is withdrawn.

CI floors sit under this run so a regression fails the build: held-out accuracy and hybrid 0.60, macro recall 0.60, conflict accuracy 0.50, rules precision 0.70, citation coverage 1. A draft with no citation, a citation that was not retrieved, or an injected customer message that changes the action also fails the build.

## Drafter

The default drafter does not call a model. It fills the `transfer-chase-v1` template with the first retrieved event and the runbook paragraphs for the chosen reason, then a guard checks the action, the citations, unmasked personal data, amounts that are not in the evidence, and the refusal rules. An optional `IChatClient` (Azure OpenAI or Ollama) can be selected with environment variables. It is off by default. Its text goes through the same guard. If the guard rejects it, or the daily cost cap is already reached, or token prices are not set while the cap is on, the template draft is kept. Hosted calls log token counts and an estimated cost from prices the operator sets. This card does not quote a hosted latency, token count or cost: CI and the public demo do not call a model. The draft scorecard measures the template on the golden set, including latency, and marks Ollama and Azure OpenAI as not run when they were not called.

On this golden set the drafter refused 7 of 84 cases because the chosen reason had no retrieved event. The other 77 cited only retrieved ids.

Customer message text is untrusted. It is shown on the timeline and is not retrieved as evidence.

## Data and privacy

Training, eval and the 42 demo cases are fictional: made-up schemes, made-up people, `example.test` mail, and a teaching SLA of 15 days. The API masks names, mail, phone numbers, addresses, account references and identifier-shaped tokens before storage, and the logger masks every line. The workbench does not show the unmasked values.

## Human oversight

Nothing is sent. Approve, edit and reject append a row to the governance log: model version, prompt version, rules version, drafter version, evidence ids, decision, reviewer, and the text that was recorded. The log table rejects updates and deletes.

## Limitations

- Seven stuck reasons, chosen as a teaching set. Not a taxonomy from a transfer network.
- Runbook text is a teaching note (`RB-NOTE-01` is cited on every non-refused draft). It is not a provider procedure and not tax advice.
- The optional chat model is not in the measured accuracy table. Only the guard and the template path were scored.
- A cited draft can still be the wrong chase. On this run the chosen action matched the recorded label on 58 of 77 drafts. A person still has to approve it.
- Macro recall of 0.692 means some reasons, especially a partial transfer, are recovered much less often than a silent ceding scheme.
