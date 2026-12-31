param([ValidateSet("all","ApexLab","ApexLab10K","ApexLabTurbo","ApexLabAero","ApexLabAttack")][string]$Version="all")
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $compiler)) { throw "Install .NET Framework 4.x x64 first." }
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Path bin -Force | Out-Null
    foreach ($game in 'ApexLab','ApexLab10K','ApexLabTurbo','ApexLabAero','ApexLabAttack') {
        if ($Version -ne 'all' -and $Version -ne $game) { continue }
        $files = @("src\$game\Game.cs")
        if (Test-Path "src\$game\Engine.cs") { $files += "src\$game\Engine.cs" }
        & $compiler /nologo /codepage:65001 /optimize+ /platform:x64 /target:winexe /r:vendor\OpenTK.dll /resource:vendor\OpenTK.dll,tk /resource:licenses\OpenTK.txt,OpenTK-License "/out:bin\$game.exe" @files
        if ($LASTEXITCODE -ne 0) { throw "Build failed for $game" }
        Write-Host "Built bin\$game.exe"
    }
} finally { Pop-Location }
