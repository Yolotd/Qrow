$ErrorActionPreference='Stop'
$dist=Join-Path (Split-Path $PSScriptRoot -Parent) 'dist'
$portable=Join-Path $dist 'Qrow-win-x64.zip'
$installer=Join-Path $dist 'Qrow-Setup.exe'
$expected=@('Qrow.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','WebView2-LICENSE.txt','WebView2-NOTICE.txt','THIRD-PARTY-NOTICES.txt','LICENSE-Lobe.txt','LICENSE.txt','providers.md','SECURITY.md')
if(Test-Path -LiteralPath (Join-Path $dist 'Qrow/Qrow.channel')){$expected+='Qrow.channel'}
$archive=[IO.Compression.ZipFile]::OpenRead($portable)
try {
    if(Compare-Object $expected $archive.Entries.FullName -CaseSensitive){throw 'Unexpected portable package contents'}
    foreach($entry in $archive.Entries){
        $file=Join-Path $dist 'Qrow' $entry.FullName
        $stream=$entry.Open()
        try {
            if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $file).Hash){
                throw "Portable package differs from current build: $($entry.FullName)"
            }
        }finally{$stream.Dispose()}
    }
}finally{$archive.Dispose()}
# Read the embedded bytes without invoking the installer or locking the file on disk.
$assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($installer))
$stream=$assembly.GetManifestResourceStream('payload.zip')
if(!$stream){throw 'Installer payload missing'}
try {
    if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $portable).Hash){
        throw 'Installer payload differs from verified portable ZIP'
    }
}finally{$stream.Dispose()}
Write-Output 'Payload PASS: current binaries, every portable entry and embedded installer ZIP match'
