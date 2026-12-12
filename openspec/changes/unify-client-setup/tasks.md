## 1. Design

- [x] 1.1 Artboard 3 `docs/ui-proposal/Clients.dc.html` from the reference, `canvas.json`, UI proposal README
- [ ] 1.2 Update the claude.ai design canvas from `docs/ui-proposal/` (owner)

## 2. Core (tests first)

- [ ] 2.1 Copilot CLI: path, entry, command, write, detect, remove, CLI lookup (D2, D3). Verify: `ClientSetupFamilyTests.Copilot_cli_*`
- [ ] 2.2 OpenCode on Windows: format 1.x/2.x, write on the detected level, comments and other servers kept, "check", remove (D5, D6). Verify: `ClientSetupFamilyTests.Opencode_*`
- [ ] 2.3 OpenCode in WSL: path, entry, prompt. Verify: `ClientSetupFamilyTests.Wsl_*`
- [ ] 2.4 Detection by program, moved folder for the new clients, handshake names (D4, D7, D12). Verify: `ClientSetupTests`
- [ ] 2.5 Prompts, targets, test question, no secrets (D10). Verify: `ClientPromptTests`

## 3. Manager

- [ ] 3.1 `ToolCard`, `ClientCard`, toggle, folded prompt, OpenCode Desktop (D1). Verify: page tests in `OutlookMcp.IntegrationTests`
- [ ] 3.2 `ClientsView.xaml` after the artboard, banner above the cards, texts in `Strings.resx`
- [ ] 3.3 Overview: client list, "Register again" for the new clients (D7, D12)

## 4. Docs and close

- [ ] 4.1 Manual `manager.md` and `troubleshooting.md`, README, CHANGELOG, UI proposal README
- [ ] 4.2 Build, all tests, licences and `openspec validate --all --strict` green
- [ ] 4.3 Screenshots rendered by `screenshots.yml` and committed
- [ ] 4.4 Try Copilot CLI and OpenCode 1.x/2.x on a real machine (owner)
