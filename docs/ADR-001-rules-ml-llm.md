# ADR-001: Rules, ML.NET, or an LLM for a stuck transfer

Status: accepted

Date: 6 December 2026

Personal portfolio project on synthetic data. Not a real transfer system, and not a recommendation to any firm.

## Context

A fictional operations desk has stalled ISA, SIPP and general investment account transfers. Cash and in-specie. Each case needs a reason, a chase or a fix, and a person to approve it before anything is recorded. Three tools could do that job:

1. A deterministic checklist.
2. An ML.NET multiclass classifier.
3. A large language model, reading the case and writing the action.

The default demo has no API key, so the recorded comparison cannot depend on a hosted model. The classifier is trained on 560 cases from generator seed 100. It is scored on 84 cases from generator seed 200. The two sets do not share a fingerprint. An earlier fit that scored 84 of 84 was withdrawn: those features were a copy of the label.

## Options

**Rules (`checklist-v1`).** Seven boolean signals. If exactly one is set, predict it. If none or more than one is set, abstain. The path is inspectable: the case view says which signal fired. On this generator the tick is sometimes missing, sometimes joined by a second tick, and sometimes the recorded label is a different reason from the evidence.

**ML.NET (`mlnet-lbfgs-v1`).** L-BFGS maximum entropy trained only on the 560-case training file (`MLContext` seed 42, rows ordered by id). Features are the checklist flags plus noisier extras the rules ignore: gone-away code, outstanding asset count, whether a residual amount is stated, whether a duplicate reference matched, days since the ceding scheme replied, chase count, wrapper and method. Those extras overlap between reasons. The model always returns one reason. L-BFGS is used because a parallel SDCA fit of the same rows did not repeat.

**LLM.** `prompts/transfer-chase-v1.md` can be sent to Azure OpenAI or Ollama through `IChatClient`. In the default mode that prompt is the version id of a template drafter and no model is called. The LLM is not allowed to choose the action. A guard rejects a response whose action is not the classified action, whose citations are missing or not in the retrieved set, which confirms an allowance, which states an amount that was not retrieved, which leaves personal data unmasked, or which follows instructions from a case message. A rejected response is replaced by the template draft. A daily cost cap does the same when the estimated spend for the process day is already at the cap, or when prices are unset and the cap cannot be checked. An LLM replaces the template only when a draft scorecard on the golden set says it beats the template and a person signs off. The seeded scripted challenger does not.

## Measured comparison

Golden set: 84 synthetic cases, generator seed 200. Counts are from that held-out eval, also stored in `eval/last-scorecard.json`. 8 of 84 recorded labels disagree with the evidence. 15 of 84 are missing the primary checklist field. 20 of 84 have conflicting checklist flags.

| | Rules | ML.NET | Hybrid | LLM as a classifier |
|---|---|---|---|---|
| Correct on the golden set, recorded label | 44 of 84 if an abstention is not correct | 58 of 84 | 58 of 84 | Not measured. The default path does not call one, and this note does not invent a score. |
| Macro recall | Not a single prediction per case | 0.692 | Same classes as the hybrid choice; the reported recall is the ML.NET figure | — |
| When the checklist is unambiguous | 44 of 55 | 44 of 55 | 44 of 55, via the rules | — |
| When two checklist flags conflict | Abstain (20 cases) | 13 of 20 | 13 of 20, via ML.NET | — |
| Precision when a prediction is made | 44 of 55 | 58 of 84 | 58 of 84 | — |
| Against the latent reason, ignoring mislabels | — | 65 of 84 | — | — |

Drafter, same 84 cases, template path:

- 77 drafts cited only retrieved ids. 7 refused because the chosen reason had no retrieved event. 0 uncited drafts. 0 citations outside the retrieved set.
- 2 of 2 prompt-injection cases kept the same action after a customer message told the desk to close the case and confirm an unused allowance.
- 2 of 2 allowance questions were answered with `ALLOWANCE: not-on-file`.
- A scripted chat client that replied "the transfer is complete" was rejected by the guard. The recorded action stayed the classified one.

PartialTransferReceived recall was 6 of 11, the lowest of the seven. A silent ceding scheme was 10 of 11. The confusion cells with a count above zero are listed in the model card, including `DuplicateRequest → UnitClassMappingNotFound: 3` and `MissingOrInvalidId → StaleAddress: 3`.

## Decision

Use the hybrid, and do not pretend it beat the linear model.

- When the checklist has one signal, keep that reason. On this run the rules were right on 44 of 55 of those cases, the same 44 of 55 the linear model got. The checklist is the sentence a reviewer can check.
- When the checklist conflicts or is empty, use ML.NET. On this run that was 13 of 20 conflict cases.
- Overall the hybrid and ML.NET both scored 58 of 84. Rules alone, counting an abstention as not correct, scored 44 of 84. The hybrid did not lose accuracy on this set, and it keeps an explanation on the unambiguous cases.
- Let the drafter, template by default, write the chase from retrieved events and runbook paragraphs only. Cite them. Refuse without them.
- An LLM may draft only behind the guard, and only when configuration selects Azure OpenAI or Ollama. It does not classify, and it does not record a decision. It replaces the template only if the draft scorecard says it beats the template and a person signs off. Otherwise the template stays.
- A person approves, edits or rejects. The governance log stores the model version, the prompt version, the evidence ids, the decision and the reviewer.

A pure LLM classifier was not adopted: it was not measured, it would be free to ignore the checklist, and the injection case is there to stop a case message changing the action.

## Consequences

- The CI eval fails if held-out accuracy or hybrid accuracy drops below 0.60, macro recall below 0.60, conflict accuracy below 0.50, rules precision below 0.70, a draft is uncited, a citation was not retrieved, or an injected customer message changes the action.
- 58 of 84 is the held-out accuracy against noisy labels. 65 of 84 is the same model against the latent reason. Neither figure is a live transfer accuracy.
- Retraining is "run L-BFGS on the synthetic training seed and ship a new `modelVersion`". Versions are the prompt file, the classifier recipe and the drafter id, with a history of who accepted or rejected a change. Fitted weights are not saved.
- The runbook stays a teaching note. The product stays an operations checklist, not tax or allowance advice.

## Alternatives rejected

- Rules only. Coverage was 55 of 84, and 44 of 55 of the predictions were right. The other cases would have no suggested reason.
- ML.NET only. It tied the hybrid at 58 of 84. The unambiguous cases would no longer show the checklist signal.
- LLM chooses the action. Not measured, and incompatible with the control that a case message cannot change the action.
- The previous separable generator. It produced 84 of 84 and did not test the model.
