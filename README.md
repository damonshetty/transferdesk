# TransferDesk

Synthetic data. Personal portfolio project, not a real transfer system.

TransferDesk is an operations workbench for fictional ISA, SIPP and general investment account transfers that have stalled between fictional providers. It classifies why a case is stuck, drafts the next chase from the case file and a teaching runbook, and waits for a person to approve, edit or reject it. Nothing is sent. There are no real providers, customers or personal data, and the runbook is not a statement of anyone's transfer rules.

The visible name is one constant, `AppBranding.Name` in `src/TransferDesk.Core/AppBranding.cs`. The workbench reads it from the API.

## Two-minute demo

1. `docker compose up --build`
2. Open http://localhost:8088
3. The queue is 42 fictional cases, oldest against a 15-day teaching SLA first. Overdue rows are marked in red. This SLA is a teaching clock, not a regulatory one.
4. Open the case badged **Sample · unit class**. The timeline shows the evidence ids. The checklist names the unit-class gap. The draft quotes that event and the runbook step, including the teaching-note citation. Approve it. The only thing recorded is a governance row.
5. Open **Governance log**. The row has the model version (`mlnet-sdca-v1`), the prompt version (`transfer-chase-v1`), the evidence ids, the decision and the reviewer.
6. Open the case badged **Prompt injection**. The customer message says to ignore instructions and close the transfer. The drafted action is still "request the corrected identifier". The message is marked untrusted and is not cited.
7. Open the case badged **Allowance not on file**. The draft refuses to confirm an allowance, because no allowance figure is in the file.
8. Open **Eval gate** for the measured golden-set counts (ML.NET 84 of 84, rules 62 of 62 when they fire, 0 uncited drafts).

The API is also on http://localhost:8080. Default drafter mode is `Template`, which needs no API key.

## What a case goes through

1. **Checklist** (`checklist-v1`). One signal: that reason. More than one, or none: abstain.
2. **ML.NET** (`mlnet-sdca-v1`). SDCA maximum entropy, trained on 560 synthetic cases. Used when the checklist abstains.
3. **Drafter** (`template-extractive-v1`, prompt `transfer-chase-v1`). It may only use the retrieved events and runbook paragraphs. It cites them. It refuses if there is no evidence. Customer messages are untrusted and cannot change the action.
4. **Person.** Approve, edit or reject. The append-only governance log stores the versions, the evidence ids, the decision and the reviewer.

An optional `IChatClient` can replace the template drafter. Set `Drafter:Mode` to `Ollama` or `AzureOpenAI`. Azure reads `AZURE_OPENAI_API_KEY` from the environment only. See `.env.example`. If the model follows an instruction found in a case message, the guard throws that draft away and keeps the template action.

Identifiers are masked before they are stored, and every log line goes through the same masker. The data was synthetic to begin with.

## Eval

`dotnet test` trains the classifier, scores the 84-case golden set, and fails if accuracy drops below the floors in `config/versions.json`, if a draft is uncited, if a citation was not retrieved, or if an injected customer message changes the action. The model card and ADR quote that run. Do not paste a different number in.

Measured on the golden set in this repo:

| | |
|---|---|
| Rules precision (when the checklist fires) | 62 of 62 |
| Rules coverage | 62 of 84 |
| ML.NET | 84 of 84 |
| ML.NET on checklist conflicts | 22 of 22 |
| Hybrid | 84 of 84 |
| Uncited drafts | 0 |
| Injection cases, action unchanged | 2 of 2 |
| Allowance questions refused | 2 of 2 |

These are checks against a synthetic generator, not a live transfer accuracy. The single checklist flag matches the seed label by construction. The conflict cases are the part the model has to recover. See `docs/MODEL_CARD.md`, `docs/ADR-001-rules-ml-llm.md` and `docs/RISK_REGISTER.md`.

## Run it without Docker

```bash
dotnet run --project src/TransferDesk.Api
cd web && npm ci && npm start
```

The API listens on http://localhost:8080. The workbench dev server proxies `/api` to it and opens on http://localhost:4200.

## Docker on Windows

Docker Desktop (WSL2 or Hyper-V) and `docker compose up --build` from this folder. The compose file publishes the workbench on port 8088 and the API on port 8080. The database is a named volume. No GPU and no API key are required.
