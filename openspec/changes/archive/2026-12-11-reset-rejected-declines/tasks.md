## 1. Core (tests first)

- [x] 1.1 Tests in `VacationDeclineTests`: a rejected occurrence goes to `Scan.Rejected` and not to `Candidates`; declined, failed and cancelled ones go to neither; verify the tests fail before 1.2 and pass after it (WSL: `dotnet test --project tests/OutlookMcp.Tests`)
- [x] 1.2 `VacationScan.Rejected` and the scanner fills it (design D1)
- [x] 1.3 Tests for the store: `ResetRejectedAsync` deletes a Rejected row, leaves Declined and Failed rows alone, and after it `GetAsync` returns null; then implement `IVacationHandledStore.ResetRejectedAsync` in `SqliteVacationHandledStore`. Verify with the store tests
- [x] 1.4 Tests for the runner: `OfferAgainAsync` resets and writes one audit entry (mode `offer_again`, result `reset`, approver User, subject, no `text_edited`/`template`). The next run in mode Ask asks again the same day and in Automatic declines. It works with Read only on. Then implement `VacationDeclineRunner.OfferAgainAsync` (design D3). Verify with the runner tests
- [x] 1.5 Fix found by the owner: a run returns only what is still open (declined and failed ones leave, rejected ones move to Rejected), `VacationRunResult.Found` counts what the scan found, manual Decline sends nothing for an occurrence already declined. Verify with `A_run_lists_only_what_is_still_open_afterwards`, `A_run_in_mode_ask_…`, `Manual_decline_of_an_invitation_declined_meanwhile_sends_nothing_again`

## 2. Manager

- [x] 2.1 `VacationDeclineService.OfferAgainAsync` under the run lock. On success it moves the occurrence from `LastResult.Scan.Rejected` to `Candidates`. Verify with a build under Windows (`dotnet build OutlookMcp.slnx`)
- [x] 2.2 Page section "Rejected by you" (rows with subject, organizer · start, button "Offer again", AutomationIds `Rejected`, `OfferAgainButton`), hidden when empty. The result line uses a new string. Verify with `VacationPageTests` in the integration tests (real service and view model on the fake adapter, category Process): after Offer again the row is in `Candidates`, also with Read only on
- [x] 2.4 Page test of the reported problem: Check now, Decline on a row, the row leaves the list; after a run in mode Automatic no declined invitation is listed. Verify with `VacationPageTests` in CI
- [x] 2.3 `docs/ui-proposal/README.md`: note the section Rejected as an addition to artboard 11; verify the completeness check still lists artboard 11 as done

## 3. Docs

- [x] 3.1 `docs/manual/vacation-decline.md`: mode Ask table (Reject can be undone) and a short section "Offer a rejected invitation again"; new screenshot of the page; `CHANGELOG.md`. Verify the manual build (`build/Build-Manual.ps1`) has no broken image links

## 4. Close

- [ ] 4.1 `openspec validate --all --strict`, licence check, CI green (`gh pr checks`); the owner checks it on his computer with a test invitation he names

## Workflow follow-up

- After the merge: `openspec archive reset-rejected-declines`
