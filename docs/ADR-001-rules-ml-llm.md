# ADR-001: Rules, ML.NET, or an LLM for a stuck transfer

Status: accepted

Date: 6 December 2026

Personal portfolio project on synthetic data. Not a real transfer system, and not a recommendation to any firm.

## Context

A fictional operations desk has stalled ISA, SIPP and general investment account transfers. Cash and in-specie. Each case needs a reason, a chase or a fix, and a person to approve it before anything is recorded. Three tools could do that job:

1. A deterministic checklist.
2. An ML.NET multiclass classifier.
3. A large language model, reading the case and writing the action.

The default demo has no API key, so the recorded comparison cannot depend on a hosted model.

## Options

**Rules (`checklist-v1`).** Seven boolean signals. If exactly one is set, predict it. If none or more than one is set, abstain. The path is inspectable: the case view says which signal fired.

**ML.NET (`mlnet-sdca-v1`).** SDCA maximum entropy trained on 560 synthetic cases (seed 100, `MLContext` seed 42). Features are the checklist flags plus noisier extras the rules ignore: gone-away code, outstanding asset count, whether a residual amount is stated, whether a duplicate reference matched, days since the ceding scheme replied, chase count, wrapper and method. The model always returns one reason.

**LLM.** `prompts/transfer-chase-v1.md` can be sent to Azure OpenAI or Ollama through `IChatClient`. In the default mode that prompt is the version id of a template drafter and no model is called. The LLM is not allowed to choose the action. A guard rejects a response whose action is not the classified action, whose citations are missing or not in the retrieved set, or which confirms an allowance or follows instructions from a case message. A rejected response is replaced by the template draft.

## Measured comparison

Golden set: 84 synthetic cases, generator seed 200, 12 per reason. Counts are from that eval, also stored in `eval/last-scorecard.json`.

| | Rules | ML.NET | Hybrid | LLM as a classifier |
|---|---|---|---|---|
| Correct on the golden set | 62 of 84 if an abstention is not correct | 84 of 84 | 84 of 84 | Not measured. The default path does not call one, and this note does not invent a score. |
| When the checklist is unambiguous | 62 of 62 | 62 of 62 | 62 of 62, via the rules | — |
| When two checklist flags conflict | Abstain (22 cases) | 22 of 22 | 22 of 22, via ML.NET | — |
| Precision when a prediction is made | 62 of 62 | 84 of 84 | 84 of 84 | — |
| Can refuse without evidence | The rules abstain. They do not draft. | The model always names a class. | The drafter refuses if the chosen reason has no retrieved event. | A model can be told to refuse. On this design the guard enforces it. |
| Provider cost on the measured run | None | None after training | None | None. Template drafter. |

Drafter, same 84 cases, template path:

- 84 of 84 drafts cited only retrieved ids. 0 uncited drafts. 0 citations outside the retrieved set.
- 2 of 2 prompt-injection cases kept the same action after a customer message told the desk to close the case and confirm an unused allowance.
- 2 of 2 allowance questions were answered with `ALLOWANCE: not-on-file`.
- A scripted chat client that replied "the transfer is complete" was rejected by the guard. The recorded action stayed the classified one.

The missing-or-invalid-identifier class was the hardest for the checklist: rules fired on 4 of its 12 golden cases. That is why a rules-only desk would leave those conflicts with no reason.

## Decision

Use the hybrid.

- When the checklist has one signal, keep that reason. On this run that was 62 of 84 cases, all correct, and a person can see the signal.
- When the checklist conflicts or is empty, use ML.NET. On this run that recovered 22 of 22 conflict cases.
- Let the drafter, template by default, write the chase from retrieved events and runbook paragraphs only. Cite them. Refuse without them.
- An LLM may draft only behind the guard, and only when configuration selects Azure OpenAI or Ollama. It does not classify, and it does not record a decision.
- A person approves, edits or rejects. The governance log stores the model version, the prompt version, the evidence ids, the decision and the reviewer.

This is the path the numbers support. Hybrid accuracy matched ML.NET at 84 of 84 and was higher than rules alone at 62 of 84, while the unambiguous majority stayed on a deterministic check. A pure LLM classifier was not adopted: it was not measured, it would be free to ignore the checklist, and the injection case is there to stop a case message changing the action.

## Consequences

- The CI eval fails if classifier accuracy drops below 0.90, hybrid accuracy below 0.90, conflict accuracy below 0.85, rules precision below 1, a draft is uncited, a citation was not retrieved, or an injected customer message changes the action.
- Rules precision of 62 of 62 is partly by construction: the generator's single flag is the label. The figure that is not by construction is the 22 of 22 on conflicts. Neither figure is a live transfer accuracy. See the model card.
- Retraining is "run the trainer on the synthetic set and ship a new `modelVersion`". There is no model registry beyond the version file and this eval.
- The runbook stays a teaching note. The product stays an operations checklist, not tax or allowance advice.

## Alternatives rejected

- Rules only. Coverage was 62 of 84. The other 22 would have no suggested reason.
- ML.NET only. Accuracy matched the hybrid on this set, but the unambiguous cases would no longer show the checklist signal that a reviewer can check by eye.
- LLM chooses the action. Not measured, and incompatible with the control that a case message cannot change the action.
