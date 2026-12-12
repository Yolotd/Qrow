$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
# Heuristic only. Review source, dependencies and commit metadata separately.
$commits=@(git rev-list --all)
if($LASTEXITCODE -or !$commits.Count){throw 'No Git history available'}
$pattern='(sk-[[:alnum:]_-]{24,}|gh[pousr]_[[:alnum:]]{30,}|-----BEGIN [A-Z ]*PRIVATE KEY-----|[A-Za-z]:[/\\]Users[/\\][^/\\ ]+|AIQUOTA_[A-Z_]+_KEY=[^[:space:]]{12,})'
foreach($commit in $commits){
    $names=git ls-tree -r --name-only $commit
    if($LASTEXITCODE -or ($names -match '(^|/)(node_modules|build|archive|dist|screenshots|test-profile|\.env[^/]*)(/|$)|\.(exe|dll|log|jsonl|db|pfx|key|zip|session)$|^(?!src/assets/|docs/media/qrow-(light|dark)\.png$).*\.png$')){
        throw "Check tracked files in $commit"
    }
    $hits=git grep -IlE $pattern $commit --
    if($LASTEXITCODE -ne 1){throw "Check history in $commit ($hits)"}
}
function Test-PublicBytes([byte[]]$Data){
    foreach($encoding in [Text.Encoding]::UTF8,[Text.Encoding]::Unicode){
        $text=$encoding.GetString($Data)
        foreach($path in $env:USERPROFILE,$PWD.Path){
            if($path -and ($text.Contains($path) -or $text.Contains($path.Replace('\','/')))){
                throw 'Local absolute path detected in release'
            }
        }
    }
}
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
Test-PublicBytes ([IO.File]::ReadAllBytes((Resolve-Path dist/Qrow-Setup.exe).Path))
foreach($name in 'Qrow-win-x64.zip','Qrow-source.zip','Qrow-Tester.zip'){
    $zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path "dist/$name").Path)
    try{
        foreach($entry in $zip.Entries){
            $stream=$entry.Open()
            $copy=[IO.MemoryStream]::new()
            try{$stream.CopyTo($copy);Test-PublicBytes $copy.ToArray()}
            finally{$stream.Dispose();$copy.Dispose()}
        }
    }finally{$zip.Dispose()}
}
$notices=[IO.File]::ReadAllText((Resolve-Path 'src/ui/THIRD-PARTY-NOTICES.txt').Path).Replace([string][char]13,'')
foreach($dir in 'vendor','node_modules/react','node_modules/react-dom','node_modules/scheduler','node_modules/@ui-sdk/core','node_modules/@ui-sdk/react','node_modules/tailwindcss'){
    $license=[IO.File]::ReadAllText((Resolve-Path "src/ui/$dir/LICENSE").Path).Replace([string][char]13,'').Trim()
    if(!$license -or !$notices.Contains($license)){throw "Missing full license for $dir"}
    if(Get-ChildItem -LiteralPath "src/ui/$dir" -Filter 'NOTICE*' -File){throw "Review new NOTICE for $dir"}
}
$files=@{'LICENSE.txt'='LICENSE';'THIRD-PARTY-NOTICES.txt'='src/ui/THIRD-PARTY-NOTICES.txt';'LICENSE-Lobe.txt'='src/assets/LICENSE-Lobe.txt';'WebView2-LICENSE.txt'='build/webview/LICENSE.txt';'WebView2-NOTICE.txt'='build/webview/NOTICE.txt'}
$archive=[IO.Compression.ZipFile]::OpenRead((Resolve-Path 'dist/Qrow-win-x64.zip').Path)
try{
    foreach($file in $files.Keys){
        $inputStream=$archive.GetEntry($file).Open()
        try{if((Get-FileHash -InputStream $inputStream).Hash -ne (Get-FileHash -LiteralPath $files[$file]).Hash){throw "Changed license file $file"}}
        finally{$inputStream.Dispose()}
    }
}finally{$archive.Dispose()}
Write-Output "History ($($commits.Count) commits), installer, archive path and license file checks passed."
