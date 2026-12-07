$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet publish src/Loyalty.Wpf/Loyalty.Wpf.csproj -c Release -r win-x64 --self-contained true -p:PublishProfile=Windows-x64 -p:DebugType=embedded
    if ($LASTEXITCODE -ne 0) { throw "Publish failed: $LASTEXITCODE" }
    Write-Host "EXE: $PSScriptRoot\artifacts\win-x64\LoyaltyApp.exe"
} finally { Pop-Location }
