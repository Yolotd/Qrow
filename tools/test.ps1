param([switch]$Live)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
& ./build/Probe.exe
if($LASTEXITCODE){throw 'Offline tests failed'}
& ./build/UpdateTests.exe
if($LASTEXITCODE){throw 'Update tests failed'}
& ./build/checks/UpdateInstallTests.exe --test-update
if($LASTEXITCODE){throw "Update handoff tests failed: $LASTEXITCODE"}
& ./build/SignInTests.exe
if($LASTEXITCODE){throw 'Sign-in tests failed'}
& ./build/PrivacyTests.exe
if($LASTEXITCODE){throw 'Privacy checks failed'}
foreach($line in Get-Content dist/SHA256SUMS.txt){
    $hash,$name=$line -split '  ',2
    if($name -notin 'Qrow-win-x64.zip','Qrow-Setup.exe','Qrow-Tester.zip' -or (Get-FileHash -LiteralPath (Join-Path dist $name)).Hash -ne $hash){throw 'Package mismatch'}
}
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$tester=[IO.Compression.ZipFile]::OpenRead((Resolve-Path dist/Qrow-Tester.zip).Path)
try{
    if(Compare-Object @('Qrow-Setup.exe','测试须知.txt') $tester.Entries.FullName -CaseSensitive){throw 'Unexpected tester files'}
    foreach($entry in $tester.Entries){
        $file=if($entry.Name -eq 'Qrow-Setup.exe'){'dist/Qrow-Setup.exe'}else{'docs/testing.md'}
        $inputStream=$entry.Open()
        try{if((Get-FileHash -InputStream $inputStream).Hash -ne (Get-FileHash $file).Hash){throw 'Tester archive mismatch'}}
        finally{$inputStream.Dispose()}
    }
}finally{$tester.Dispose()}
$z=[IO.Compression.ZipFile]::OpenRead((Resolve-Path dist/Qrow-win-x64.zip).Path)
try {
    $expected=@('Qrow.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','WebView2-LICENSE.txt','WebView2-NOTICE.txt','THIRD-PARTY-NOTICES.txt','LICENSE-Lobe.txt','LICENSE.txt','providers.md','SECURITY.md')
    if(Compare-Object $expected $z.Entries.FullName -CaseSensitive){throw 'Unexpected distribution content'}
}finally{$z.Dispose()}
$testDir=Join-Path $PWD 'build\checks\release'
New-Item -ItemType Directory -Path $testDir -Force | Out-Null
Expand-Archive dist/Qrow-win-x64.zip -DestinationPath $testDir -Force
$app=Join-Path $testDir 'Qrow.exe'
foreach($binary in $app,'dist/Qrow-Setup.exe'){
    $info=(Get-Item -LiteralPath $binary).VersionInfo
    if($info.ProductName -ne 'Qrow' -or $info.ProductVersion -ne '1.0' -or $info.FileVersion -ne '1.0.0.0'){throw "Unexpected version in $binary"}
}
if((Get-FileHash (Join-Path $testDir 'LICENSE.txt')).Hash -ne (Get-FileHash LICENSE).Hash){throw 'MIT license mismatch'}
$exe=[Text.Encoding]::Unicode.GetString([IO.File]::ReadAllBytes($app))
if($exe -match 'live\.png|detail\.png|check\.txt|build/checks/glass|--exercise'){throw 'Diagnostic strings in shipping app'}
if([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($app)) -match 'CopyFromScreen|GlassProbe|StripProbe'){throw 'Desktop diagnostic code in shipping app'}
$panel=[IO.File]::ReadAllText((Resolve-Path 'build/panel.html').Path)
if(![Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($app)).Contains($panel)){throw 'Stale embedded panel. Rebuild the Windows package.'}
$guard=Start-Process -FilePath $app -ArgumentList '--self-test' -WindowStyle Hidden -PassThru
if(!$guard.WaitForExit(10000) -or $guard.ExitCode -ne 2){throw 'Release diagnostic guard failed'}
Copy-Item -LiteralPath dist/Qrow-Setup.exe -Destination $testDir -Force
function Invoke-QuotaSelfTest([string]$FileName){
    $p=Start-Process -FilePath (Join-Path $testDir $FileName) -ArgumentList '--self-test' -WindowStyle Hidden -PassThru
    if(!$p.WaitForExit(150000)){throw "$FileName timed out"}
    if($p.ExitCode -ne 0){
        $failure=Join-Path $testDir 'install-error.txt'
        if(Test-Path -LiteralPath $failure){
            $diagnostic=Get-Content -LiteralPath $failure -Raw
            Write-Output ([regex]::Matches($diagnostic,'[\w.]+Exception|0x[0-9A-Fa-f]{8}|Quota\.\w+\.\w+|stage=\w+') | ForEach-Object {$_.Value})
        }
        throw "$FileName failed with code $($p.ExitCode)"
    }
}
Invoke-QuotaSelfTest 'Qrow-Setup.exe'
Write-Output 'Install, update, uninstall, unrelated-file preservation and ZIP checks passed.'
if($Live){
    # A developer-only copy of a CLI must never make release checks pass.
    $testDir=Join-Path $PWD ('build/checks/live-'+[guid]::NewGuid().ToString('N'))
    Expand-Archive dist/Qrow-win-x64.zip -DestinationPath $testDir
    if(Test-Path -LiteralPath (Join-Path $testDir 'providers/agy.exe')){throw 'Unexpected bundled CLI'}
    Copy-Item build/QuotaDiagnostics.exe $testDir -Force
    Invoke-QuotaSelfTest 'QuotaDiagnostics.exe'
    Get-Content (Join-Path $testDir 'check.txt')
}
