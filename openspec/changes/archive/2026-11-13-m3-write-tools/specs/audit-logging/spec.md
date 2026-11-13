## ADDED Requirements

### Requirement: Who approved

Every audit entry SHALL say how the call was allowed: policy (level allowed), user (approved in dialog or toast), session (session exception), or that it was denied by policy, denied by the user or expired.

#### Scenario: Session exception
- **WHEN** a second send runs because the user chose "Für diese Sitzung immer erlauben"
- **THEN** its audit entry says approved by session
