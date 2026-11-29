param([Parameter(Mandatory)][string]$OutputPath,[ValidateSet('Debug','Release')][string]$Configuration='Release')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$project=Join-Path $root 'BrowserUI/VladislavTsurikov.ConsoleKit.Browser/VladislavTsurikov.ConsoleKit.Browser.csproj'
$target=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
$work=Join-Path ([IO.Path]::GetTempPath()) ('consolekit-publish-'+[Guid]::NewGuid())
try {
    dotnet publish $project -c $Configuration -p:WasmBuildNative=true -o $work
    if ($LASTEXITCODE) { throw 'ConsoleKit browser publish failed.' }
    if (!(Test-Path (Join-Path $work 'wwwroot/index.html'))) { throw 'ConsoleKit browser index missing.' }
    New-Item -ItemType Directory -Force $target | Out-Null
    Copy-Item (Join-Path $work 'wwwroot/*') $target -Recurse -Force
} finally {
    if (Test-Path $work) { Remove-Item $work -Recurse -Force }
}