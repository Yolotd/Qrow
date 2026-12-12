param([switch]$Live)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
& ./build/Probe.exe
if($LASTEXITCODE){throw 'Offline tests failed'}
foreach($line in Get-Content dist/SHA256SUMS.txt){
    $hash,$name=$line -split '  ',2
    if($name -notin 'AIQuota-win-x64.zip','AIQuota-Setup.exe' -or (Get-FileHash -LiteralPath (Join-Path dist $name)).Hash -ne $hash){throw 'Package mismatch'}
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$z=[IO.Compression.ZipFile]::OpenRead((Resolve-Path dist/AIQuota-win-x64.zip).Path)
try {
    $expected=@('AIQuota.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','WebView2-LICENSE.txt','WebView2-NOTICE.txt','THIRD-PARTY-NOTICES.txt','LICENSE-Lobe.txt','providers.md')
    if(Compare-Object $expected $z.Entries.FullName -CaseSensitive){throw 'Unexpected distribution content'}
}finally{$z.Dispose()}
$testDir=Join-Path $PWD 'build\checks\release'
New-Item -ItemType Directory -Path $testDir -Force | Out-Null
Copy-Item -LiteralPath dist/AIQuota-Setup.exe -Destination $testDir -Force
function Invoke-QuotaSelfTest([string]$FileName){
    $p=Start-Process -FilePath (Join-Path $testDir $FileName) -ArgumentList '--self-test' -WindowStyle Hidden -PassThru
    if(!$p.WaitForExit(95000)){throw "$FileName timed out"}
    if($p.ExitCode -ne 0){throw "$FileName failed with code $($p.ExitCode)"}
}
Invoke-QuotaSelfTest 'AIQuota-Setup.exe'
Write-Output 'Install, update, uninstall, unrelated-file preservation and ZIP checks passed.'
if($Live){
    Expand-Archive dist/AIQuota-win-x64.zip -DestinationPath $testDir -Force
    if(Test-Path -LiteralPath build/providers/agy.exe){
        New-Item -ItemType Directory -Force -Path (Join-Path $testDir 'providers') | Out-Null
        Copy-Item -LiteralPath build/providers/agy.exe -Destination (Join-Path $testDir 'providers') -Force
    }
    Invoke-QuotaSelfTest 'AIQuota.exe'
    Get-Content (Join-Path $testDir 'check.txt')
}
