$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Push-Location $PSScriptRoot
try {
    $out = Join-Path $PSScriptRoot 'docs\downloads'
    $shared = @('build.ps1','BUILD.md','THIRD_PARTY.md','licenses/OpenTK.txt','licenses/Three.txt','vendor/OpenTK.dll')
    function Write-SourceBundle([string]$name,[string[]]$paths) {
        $path = Join-Path $out $name
        $stream = [IO.File]::Open($path,[IO.FileMode]::Create)
        try {
            $zip = [IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
            try {
                foreach ($entry in $paths) {
                    $file = Join-Path $PSScriptRoot $entry
                    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file,$entry)
                }
            } finally { $zip.Dispose() }
        } finally { $stream.Dispose() }
    }
    $all = $shared + @('docs/play/Apex.html','docs/play/Apex3D.html')
    foreach ($game in 'ApexLab','ApexLab10K','ApexLabTurbo','ApexLabAero','ApexLabAttack') {
        $files = @("src/$game/Game.cs")
        if (Test-Path "src/$game/Engine.cs") { $files += "src/$game/Engine.cs" }
        Write-SourceBundle "$game-source.zip" ($shared + $files)
        $all += $files
    }
    Write-SourceBundle 'APEX-Sources.zip' $all
    $targets = @(Get-ChildItem "$out\*.exe","$out\*.zip","docs\play\*.html" -File | Sort-Object Name)
    $lines = foreach ($target in $targets) {
        $relative = $target.FullName.Substring($PSScriptRoot.Length+1).Replace('\','/')
        (Get-FileHash $target.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $relative
    }
    $lines | Set-Content "$out\SHA256SUMS.txt" -Encoding ascii
} finally { Pop-Location }
