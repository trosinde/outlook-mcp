<#
  Publishes the shipped files self-contained for win-x64 and zips them (spec section 8).
  Same command in CI, in the release workflow and locally:
    pwsh tools/publish.ps1 -Version 0.2.0 [-Output publish]
  Ships manager, bridge and COM adapter; the fake adapter is test-only and never included.
#>
param(
    [Parameter(Mandatory)] [string] $Version,
    [string] $Output = "publish",
    [string] $Configuration = "Release"
)

$ErrorActionPreference = "Stop"
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') {
    throw "Version '$Version' is not SemVer (e.g. 1.2.3 or 1.2.3-rc.1)."
}

$root = Split-Path -Parent $PSScriptRoot
$folder = Join-Path $root "$Output/OutlookMcp"
$zip = Join-Path $root "$Output/OutlookMcp-$Version-win-x64.zip"
if (Test-Path $folder) { Remove-Item -Recurse -Force $folder }
if (Test-Path $zip) { Remove-Item -Force $zip }

foreach ($project in "src/OutlookMcp.Manager", "src/OutlookMcp.Stdio", "src/OutlookMcp.Outlook") {
    dotnet publish (Join-Path $root $project) -c $Configuration -r win-x64 --self-contained "-p:Version=$Version" -o $folder
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Get-ChildItem $folder -Filter *.pdb | Remove-Item
foreach ($required in "OutlookMcp.exe", "OutlookMcpManager.exe", "OutlookMcp.Outlook.dll") {
    if (-not (Test-Path (Join-Path $folder $required))) { throw "$required missing in $folder" }
}
if (Test-Path (Join-Path $folder "OutlookMcp.Fake.dll")) { throw "The fake adapter must not be shipped." }

Compress-Archive -Path "$folder/*" -DestinationPath $zip
Write-Host "Created $zip"
