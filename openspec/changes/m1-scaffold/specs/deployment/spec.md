## ADDED Requirements

### Requirement: Central build settings

The SDK version SHALL be pinned in global.json; language version, nullable, warnings as errors and analyzers SHALL be set once in Directory.Build.props, and package versions once in Directory.Packages.props.

#### Scenario: Package version
- **WHEN** a project references a package
- **THEN** its version comes from Directory.Packages.props only

### Requirement: Specs checked in CI

The pipeline SHALL run openspec validate in strict mode and SHALL fail if a spec or change is invalid.

#### Scenario: Invalid change
- **WHEN** a pull request contains a requirement without scenario
- **THEN** the pipeline fails before building
