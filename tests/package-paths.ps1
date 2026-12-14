# Run after the regular build. The child PowerShell starts in the old tree.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$base=Join-Path $root 'build/checks' ('package-paths-'+[guid]::NewGuid().ToString('N'))
$old=Join-Path $base 'old'
$new=Join-Path $base 'new'
foreach($dir in 'src/ui','tests','tools','build','docs'){
    New-Item -ItemType Directory -Path (Join-Path $new $dir) -Force | Out-Null
}
New-Item -ItemType Directory -Path (Join-Path $old 'dist') -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'dist/Qrow') -Destination (Join-Path $old 'dist') -Recurse
foreach($pattern in 'src/*.cs','src/*.manifest','src/issuer.pub','src/release.pub','src/assets','src/ui/THIRD-PARTY-NOTICES.txt','tests/*.cs',
    'tools/build.ps1','tools/verify-payload.ps1','docs/providers.md','docs/testing.md','build/webview.zip',
    'build/panel.html','LICENSE','SECURITY.md'){
    Copy-Item -Path (Join-Path $root $pattern) -Destination (Join-Path $new (Split-Path $pattern -Parent)) -Recurse
}
$hostPath=Join-Path $new 'src/Host.cs'
$original=[IO.File]::ReadAllText($hostPath)
$changed=$original+[Environment]::NewLine+'internal static class PackageFixture { public const string Label="new native build"; }'
[IO.File]::WriteAllText($hostPath,$changed)
Push-Location -LiteralPath $old
try{
    & pwsh -NoProfile -File (Join-Path $new 'tools/build.ps1') -SkipUi
    if($LASTEXITCODE){throw 'Build from different working directory failed'}
}finally{Pop-Location}
if((Get-FileHash (Join-Path $old 'dist/Qrow/Qrow.exe')).Hash -eq (Get-FileHash (Join-Path $new 'dist/Qrow/Qrow.exe')).Hash){
    throw 'Expected two different native programs'
}
& (Join-Path $new 'tools/verify-payload.ps1')
Write-Output 'Cross-directory package PASS: same page, different native builds'
