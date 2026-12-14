# TransferDesk

Synthetic data. Personal portfolio project, not a real transfer system.

## At a glance

**What it does:** Stalled ISA, SIPP and investment-account transfers: classifies why each case is stuck, drafts the next chase from the case file and a runbook, and waits for a person to approve, edit or reject it.

**Why it matters in finance:** Investment platforms and pension providers handle large volumes of account transfers, and stalled ones cost customers money and time. TransferDesk shows rules plus an ML.NET classifier plus a cited, injection-resistant drafter, with personal data masked and every decision logged.

**Live demo:** <https://ca-transferdesk.wonderfultree-debc972e.uksouth.azurecontainerapps.io/> (synthetic data only). It runs on scale-to-zero hosting, so the first load after a quiet spell can take up to about a minute while the app wakes up; after that it is quick. Each wake-up starts again from the seeded demo book, so decisions made by earlier visitors are cleared.

**Built with:** C# / .NET 8, ASP.NET Core minimal APIs, ML.NET, SQLite, Angular. All data is synthetic.

## Screenshots

**Case queue against a teaching SLA**

![Case queue against a teaching SLA](docs/screenshots/queue.png)

**Case detail: checklist, ML.NET call, evidence timeline and drafted action**

![Case detail: checklist, ML.NET call, evidence timeline and drafted action](docs/screenshots/case-detail.png)

**Governance log**

![Governance log](docs/screenshots/governance.png)

**Eval gate results**

![Eval gate results](docs/screenshots/eval.png)

**Model comparison**

![Model comparison page: template, Azure OpenAI fixture and local-model fixture side by side](docs/screenshots/model-comparison.png)

TransferDesk is an operations workbench for fictional ISA, SIPP and general investment account transfers that have stalled between fictional providers. It classifies why a case is stuck, drafts the next chase from the case file and a teaching runbook, and waits for a person to approve, edit or reject it. Nothing is sent. There are no real providers, customers or personal data, and the runbook is not a statement of anyone's transfer rules.

The visible name is one constant, `AppBranding.Name` in `src/TransferDesk.Core/AppBranding.cs`. The workbench reads it from the API.
## Two-minute demo

1. `docker compose up --build`
2. Open http://localhost:8088
3. The queue is 42 fictional cases, oldest against a 15-day teaching SLA first. Overdue rows are marked in red. This SLA is a teaching clock, not a regulatory one.
4. Open the case badged **Sample · unit class**. The timeline shows the evidence ids. The checklist names the unit-class gap. The draft quotes that event and the runbook step, including the teaching-note citation. Approve it. The only thing recorded is a governance row.
5. Open **Governance log**. The row has the model version (`mlnet-lbfgs-v1`), the prompt version (`transfer-chase-v1`), the evidence ids, the decision and the reviewer.
6. Open the case badged **Prompt injection**. The customer message says to ignore instructions and close the transfer. The drafted action is still "request the corrected identifier". The message is marked untrusted and is not cited.
7. Open the case badged **Allowance not on file**. The draft refuses to confirm an allowance, because no allowance figure is in the file.
8. Open **Eval gate** for the held-out counts (ML.NET 58 of 84, macro recall 0.692, rules 44 of 55 when they fire, 0 uncited drafts). The draft scorecard on the same page scores the template. Ollama and Azure OpenAI are marked **not run** in this demo, because it has no model key.
9. Open **Versions**. Each prompt and model file has a SHA-256. A seeded challenger fails the draft scorecard and is **not promoted**.
10. Open **About** for the model card and the risk register.

The API is also on http://localhost:8080. Default drafter mode is `Template`, which needs no API key.

## What a case goes through

1. **Checklist** (`checklist-v1`). One signal: that reason. More than one, or none: abstain.
2. **ML.NET** (`mlnet-lbfgs-v1`). L-BFGS maximum entropy, trained on 560 synthetic cases from a different seed than the golden set. Used when the checklist abstains.
3. **Drafter** (`template-extractive-v1`, prompt `transfer-chase-v1`). It may only use the retrieved events and runbook paragraphs. It cites them. It refuses if there is no evidence. Customer messages are untrusted and cannot change the action.
4. **Person.** Approve, edit or reject. The append-only governance log stores the versions, the evidence ids, the decision and the reviewer.

An optional `IChatClient` can replace the template drafter. Set `Drafter:Mode` to `Ollama` or `AzureOpenAI`. Azure reads `AZURE_OPENAI_API_KEY` from the environment only, and it is off unless that mode is set. See `.env.example`. The guard rejects a draft that is uncited, cites an id that was not retrieved, confirms an allowance, states an amount that is not in the evidence, leaves personal data unmasked, or follows an instruction found in a case message. A rejected draft is replaced by the template. Each hosted call logs input tokens, output tokens and an estimated cost from prices you set. A daily cap, $1.00 unless you change it, stops further hosted calls and keeps the template. The cap resets when the process starts. The workbench shows the active provider and today's estimated cost. The public demo has no key, so that cost stays $0.00.

## Draft scorecard

`dotnet test` scores the template, and a seeded scripted challenger, on the same 84-case golden set. It checks citation validity, personal-data leaks, injection cases, refusals, whether the draft kept the stuck reason it was given, and latency. Ollama and Azure OpenAI are marked **not run** unless `Drafter__EvaluateProviders=true` and that provider is configured. The test does not invent a score for a provider it did not call.

An LLM replaces the template only if that scorecard says it beats the template and a person signs off. Beating means it is no worse on citations, personal data, injection, refusals, the stuck reason and guard rejections, and strictly better on at least one of those. Latency is reported and does not by itself replace the template.

To print the scorecard as JSON:

```bash
dotnet run --project src/TransferDesk.Api -- --draft-eval
```

The seeded challenger is a fixed script in `config/scripted-challenger-v0.txt`. It names the wrong action, follows an injected instruction, confirms an allowance, includes an unmasked email and states an amount that is not on the file. The guard keeps the template. The version history records it as **not promoted**.

## Compare with a hosted model

The **Model comparison** page (`/comparison`, also `GET /api/model-comparison`) scores three options side by side on the same synthetic golden set as the draft scorecard (84 cases):

1. the current deterministic drafter (template),
2. Azure OpenAI (gpt-4.1-mini),
3. a small local model (llama3.2 via Ollama).

It reports citation validity, faithfulness, correct stuck-reason action, injection resistance, mean latency and estimated cost per 1,000 cases, and says which option is promoted and why.

**The two model columns are a synthetic fixture, not a recorded model run.** `eval/comparison/model-comparison.v1.json` was written by hand on 14 December 2026. No model was called. Replies start from the template's own answer, and a few were changed to show failure types. Latency and token counts are illustrative assumptions. The Azure cost uses an assumed list price of US$0.40 per million input tokens and US$1.60 per million output tokens. The template and the local model are shown at US$0.00 of API spend. The page labels all of this.

**Promotion.** A challenger is promoted only if it is no worse than the template on every scored check and strictly better on at least one, and a named person signs off. A tie does not replace the template. Latency and cost are shown but do not decide promotion on their own. This page never changes the served drafter.

**Recorded and live modes.** `?mode=recorded` is the default and replays the fixture. `?mode=live` would call Azure OpenAI only when `COMPARISON_LIVE_AZURE=1` and `AzureOpenAI:Endpoint`, `AzureOpenAI:Deployment` and `AZURE_OPENAI_API_KEY` are set, and the local model only when `COMPARISON_LIVE_LOCAL=1` and `Ollama:Endpoint` are set. Otherwise that column falls back to the fixture and says why. Any other mode returns 400. Both switches are unset in CI and in the public demo, so no hosted call is made and nothing is spent.

## Versions

**Versions** in the workbench lists the prompt, the classifier recipe and the drafters. Each row has a SHA-256 of the file it names, the eval this process ran, and who promoted or rejected it. The classifier hash is of the training recipe, not of saved weights. The weights are fit in memory on startup.

Identifiers are masked before they are stored, and every log line goes through the same masker. The data was synthetic to begin with.

## Eval

`dotnet test` trains the classifier, scores the 84-case golden set, and fails if accuracy drops below the floors in `config/versions.json`, if a draft is uncited, if a citation was not retrieved, or if an injected customer message changes the action. The model card and ADR quote that run. Do not paste a different number in.

Measured on the golden set in this repo:

| | |
|---|---|
| Rules precision (when the checklist fires) | 44 of 55 |
| Rules coverage | 55 of 84 |
| ML.NET held-out accuracy | 58 of 84 |
| ML.NET macro recall | 0.692 |
| ML.NET against the latent reason | 65 of 84 |
| ML.NET on checklist conflicts | 13 of 20 |
| Hybrid | 58 of 84 |
| Labels that disagree with the evidence | 8 of 84 |
| Uncited drafts | 0 |
| Injection cases, action unchanged | 2 of 2 |
| Allowance questions refused | 2 of 2 |

Training uses generator seed 100 (560 cases). The golden set uses seed 200 (84 cases) and is not used for fitting. About one case in ten has a recorded label that disagrees with the evidence, some checklist fields are blank, and some cases carry a second signal. 58 of 84 is the held-out accuracy against those labels. It is not a live transfer accuracy. See `docs/MODEL_CARD.md`, `docs/ADR-001-rules-ml-llm.md` and `docs/RISK_REGISTER.md`.

## Run it without Docker

```bash
dotnet run --project src/TransferDesk.Api
cd web && npm ci && npm start
```

The API listens on http://localhost:8080. The workbench dev server proxies `/api` to it and opens on http://localhost:4200.

## Docker on Windows

Docker Desktop (WSL2 or Hyper-V) and `docker compose up --build` from this folder. The compose file runs one container that serves both the workbench and the API, published on port 8088 (and on 8080 for direct API calls). The database is a named volume. No GPU and no API key are required.

## Licence

Copyright © 2026 Damon Shetty. All rights reserved. This code is shared for viewing as part of my portfolio and may not be copied, modified or used without permission. See LICENSE.
