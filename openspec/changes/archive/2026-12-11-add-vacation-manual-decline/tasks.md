## 1. Core (tests first)

- [x] 1.1 Tests: manual decline in mode Off with own text, with template, refused in Read only; declined invitation not listed again
- [x] 1.2 `DeclineOneAsync` in the runner

## 2. Manager

- [x] 2.1 Service: `DeclineOneAsync`, waits for a running scan, removes the invitation from the list
- [x] 2.2 Page: text per invitation, Decline, Decline all; Check now saves first

## 3. Docs and close

- [x] 3.1 Manual, CHANGELOG
- [x] 3.2 CI green; owner checks on his computer
- [x] 3.3 After the merge: `openspec archive add-vacation-manual-decline`
