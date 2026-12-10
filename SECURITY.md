# Security policy

Please report vulnerabilities confidentially through
[GitHub Security Advisories](https://github.com/trosinde/outlook-mcp/security/advisories/new)
(“Report a vulnerability”). Please do not open a public issue.

Do not copy real mail content, addresses, calendar entries or customer data into the report; placeholders are enough.

You will get an answer as soon as the maintainer has reviewed the report.

## Release signature

Releases are signed with the self-signed certificate `CN=Outlook MCP Manager`. The public part is
`build/signing/OutlookMcp.cer`. It is created by `build/Setup-Repository.ps1`.

- SHA-1 thumbprint: `53CA850D4BF83AA5F000E1DB04910FF1B3AE4BA4`
- Valid until: 2029-12-10
