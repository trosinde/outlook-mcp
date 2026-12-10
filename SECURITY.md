# Security policy

Please report vulnerabilities confidentially through
[GitHub Security Advisories](https://github.com/trosinde/outlook-mcp/security/advisories/new)
(“Report a vulnerability”). Please do not open a public issue.

Do not copy real mail content, addresses, calendar entries or customer data into the report; placeholders are enough.

You will get an answer as soon as the maintainer has reviewed the report.

## Release signature

Releases are signed with the self-signed certificate `CN=Outlook MCP Manager`. The public part is
`build/signing/OutlookMcp.cer`. It is created by `build/Setup-Repository.ps1`; its thumbprint and
expiry date are added here when the certificate exists.

- SHA-1 thumbprint: *(pending – first run of `build/Setup-Repository.ps1`)*
