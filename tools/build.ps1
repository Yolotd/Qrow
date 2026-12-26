param([switch]$SkipUi,[switch]$SetupPreview,[switch]$StripProbe,[switch]$GlassProbe,[switch]$Official)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $root
$dest=Join-Path $root 'dist\Qrow'
foreach($dir in 'build','build\checks',$dest){New-Item -ItemType Directory -Force -Path $dir | Out-Null}
if(!(Test-Path 'build\webview.zip')){Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.4370.26/microsoft.web.webview2.1.0.4370.26.nupkg' -OutFile 'build\webview.zip'}
if((Get-FileHash 'build\webview.zip').Hash -ne '1C0DACAC84B70109B3FD42F90C53A0BA942ABC3A87590D7A4E0CCD86E4A06CF4'){throw 'WebView2 hash mismatch'}
if(!(Test-Path build/webview/lib/net462)){Expand-Archive build/webview.zip -DestinationPath build/webview}
if(!$SkipUi){node tools/build-ui.cjs; if($LASTEXITCODE){throw 'Frontend build failed'}}
# An older single-surface page can report ready to both WebViews but leave the
# main content bottom-aligned in a taller viewport. Reject it before packaging.
$panel=[IO.File]::ReadAllText((Join-Path $root 'build/panel.html'))
foreach($marker in '<html lang=', 'data-dock', 'dockReady', 'topSurface', 'dockAction', 'heightAck', 'copyMachine', 'autoStart', 'removalEntries', '.manual'){
    if(!$panel.Contains($marker)){throw "Incompatible panel ($marker missing). Rebuild without -SkipUi."}
}
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$sdk=Get-ChildItem "$env:ProgramFiles\dotnet\sdk" -Directory | Where-Object {Test-Path "$($_.FullName)\Roslyn\bincore\csc.dll"} | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$csc="$($sdk.FullName)\Roslyn\bincore\csc.dll"
$common=@('/nologo','/nostdlib+','/optimize+','/utf8output','/platform:x64','/langversion:latest','/codepage:65001')
foreach($dll in 'mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Web.Extensions','System.IO.Compression','System.IO.Compression.FileSystem','System.Xml','Microsoft.CSharp'){$common+="/r:$fx\$dll.dll"}
$wv=@('/win32manifest:src/Qrow.manifest','src/TrayMenu.cs','src/UpdatePanel.cs')
$common+="/r:$fx\System.Security.dll"
foreach($dll in 'WindowsBase','UIAutomationTypes','UIAutomationClient'){$wv+="/r:$fx\WPF\$dll.dll"}
Copy-Item LICENSE "$dest\LICENSE.txt" -Force
Copy-Item 'src\assets\LICENSE-Lobe.txt' $dest -Force
Copy-Item 'build\webview\NOTICE.txt' "$dest\WebView2-NOTICE.txt" -Force
foreach($dll in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll'){
 Copy-Item "build\webview\lib\net462\$dll" $dest -Force
 $wv+="/r:$dest\$dll"
}
Copy-Item 'build\webview\runtimes\win-x64\native\WebView2Loader.dll' $dest -Force
Copy-Item 'src\ui\THIRD-PARTY-NOTICES.txt' $dest -Force
Copy-Item 'docs\providers.md' $dest -Force
Copy-Item 'SECURITY.md' $dest -Force
if(Test-Path 'build\webview\LICENSE.txt'){Copy-Item 'build\webview\LICENSE.txt' "$dest\WebView2-LICENSE.txt" -Force}
$assets=@('/resource:build\panel.html,panel.html')
foreach($pic in Get-ChildItem src/assets -Filter *.png){$assets+="/resource:$($pic.FullName),$($pic.Name)"}
$base=@('src/Version.cs','src/Updates.cs','src/SignIn.cs','src/Detection.cs','src/Providers.cs','src/QuotaProcess.cs','src/Plans.cs','src/Publisher.cs','src/LocalData.cs','src/ShellLinks.cs','src/Locale.cs')
$base+=@('src/SetupText.cs','src/DialogText.cs')
$base+='src/Membership.cs'
$common+="/r:$fx\System.Management.dll"
$common+='/resource:src/issuer.pub,issuer.pub'
$common+='/resource:src/release.pub,release.pub'
if($Official){$common+='/define:QROW_OFFICIAL'}
if($GlassProbe){
    $testDir="build\checks\glass"
    New-Item -ItemType Directory -Force -Path $testDir | Out-Null
    Copy-Item "$dest\*.dll" $testDir -Force
    dotnet $csc @common @wv @assets /target:exe /define:GLASS_PROBE /main:Quota.GlassProbe "/out:$testDir\GlassProbe.exe" @base src/Host.cs src/PlanDialog.cs tests/GlassProbe.cs
    if($LASTEXITCODE){throw 'Glass probe build failed'}
    if(!$SetupPreview -and !$StripProbe){return}
}
if($StripProbe){
    dotnet $csc @common @wv @assets /target:exe /main:Quota.StripProbe "/out:build\StripProbe.exe" @base src/Host.cs src/PlanDialog.cs tests/StripProbe.cs
    if($LASTEXITCODE){throw 'Strip probe build failed'}
    if(!$SetupPreview){return}
}
dotnet $csc @common /target:exe "/out:build\MembershipTests.exe" @base tests/Membership.cs
if($LASTEXITCODE){throw 'Membership test build failed'}
dotnet $csc @common /target:exe "/out:build\Probe.exe" @base tests/Probe.cs
if($LASTEXITCODE){throw 'Probe build failed'}
dotnet $csc @common /target:exe "/out:build\PrivacyTests.exe" @base tests/Privacy.cs
if($LASTEXITCODE){throw 'Privacy tests build failed'}
dotnet $csc @common /target:exe "/out:build\UpdateTests.exe" @base tests/Updates.cs
if($LASTEXITCODE){throw 'Update tests build failed'}
dotnet $csc @common /target:exe "/out:build\SignInTests.exe" @base tests/SignInTests.cs
if($LASTEXITCODE){throw 'Sign-in tests build failed'}
if(!(Test-Path src/Host.cs)){throw 'Missing application source'}
dotnet $csc @common @wv @assets /target:winexe /win32icon:src/assets/app.ico "/out:$dest\Qrow.exe" @base src/Host.cs src/PlanDialog.cs
if($LASTEXITCODE){throw 'App build failed'}
dotnet $csc @common @wv @assets /define:QUOTA_DIAGNOSTICS /target:winexe /win32icon:src/assets/app.ico "/out:build\QuotaDiagnostics.exe" @base src/Host.cs src/PlanDialog.cs
if($LASTEXITCODE){throw 'Diagnostics build failed'}
& ./build/Probe.exe
if($LASTEXITCODE){throw 'Reader tests failed'}
# Explicit allowlist excludes optional provider binaries, local preferences and account test output.
$files=@('Qrow.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','WebView2-LICENSE.txt','WebView2-NOTICE.txt','THIRD-PARTY-NOTICES.txt','LICENSE-Lobe.txt','LICENSE.txt','providers.md','SECURITY.md')
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
if($Official){
    & "$PSScriptRoot/issuer.ps1" -SignBuild
    $files+='Qrow.channel'
}elseif(Test-Path -LiteralPath "$dest/Qrow.channel"){
    Remove-Item -LiteralPath "$dest/Qrow.channel"
}
$zipPath=Join-Path $root 'dist\Qrow-win-x64.zip'
$stream=[IO.File]::Open($zipPath,[IO.FileMode]::Create)
try{
 $zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
 try{foreach($f in $files){[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $dest $f),$f) | Out-Null}}finally{$zip.Dispose()}
}finally{$stream.Dispose()}
dotnet $csc @common /target:winexe /win32icon:src/assets/app.ico /resource:src/assets/app.png,app.png "/out:dist\Qrow-Setup.exe" "/resource:$zipPath,payload.zip" @base src/Setup.cs
if($LASTEXITCODE){throw 'Setup build failed'}
if($Official){& "$PSScriptRoot/issuer.ps1" -SignRelease | Set-Content 'dist/update-proof.txt' -Encoding ascii}
& "$PSScriptRoot/verify-payload.ps1"
dotnet $csc @common /target:exe /define:SETUP_UPDATE_TEST /resource:src/assets/app.png,app.png "/out:build\checks\UpdateInstallTests.exe" @base src/Setup.cs
if($LASTEXITCODE){throw 'Update install test build failed'}
if($SetupPreview){
    dotnet $csc @common /target:exe /define:SETUP_PREVIEW /win32icon:src/assets/app.ico /resource:src/assets/app.png,app.png "/out:build\SetupPreview.exe" @base src/Setup.cs
    if($LASTEXITCODE){throw 'Preview build failed'}
    & ./build/SetupPreview.exe
    if($LASTEXITCODE){throw 'Setup rendering failed'}
}
Get-FileHash dist/Qrow-Setup.exe,dist/Qrow-win-x64.zip | ForEach-Object {"$($_.Hash)  $([IO.Path]::GetFileName($_.Path))"} | Set-Content dist/SHA256SUMS.txt -Encoding ascii
$tester=[IO.File]::Open((Join-Path $root 'dist\Qrow-Tester.zip'),[IO.FileMode]::Create)
try{
    $zip=[IO.Compression.ZipArchive]::new($tester,[IO.Compression.ZipArchiveMode]::Create)
    try{
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Resolve-Path dist/Qrow-Setup.exe).Path,'Qrow-Setup.exe') | Out-Null
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Resolve-Path docs/testing.md).Path,'测试须知.txt') | Out-Null
    }finally{$zip.Dispose()}
}finally{$tester.Dispose()}
Get-FileHash dist/Qrow-Tester.zip | ForEach-Object {"$($_.Hash)  Qrow-Tester.zip"} | Add-Content dist/SHA256SUMS.txt -Encoding ascii
