$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
# Heuristic only. Review source, dependencies and commit metadata separately.
$commits=@(git rev-list --all)
if($LASTEXITCODE -or !$commits.Count){throw 'No Git history available'}
$pattern='(sk-[[:alnum:]_-]{24,}|gh[pousr]_[[:alnum:]]{30,}|-----BEGIN [A-Z ]*PRIVATE KEY-----|[A-Za-z]:[/\\]Users[/\\][^/\\ ]+|AIQUOTA_[A-Z_]+_KEY=[^[:space:]]{12,})'
foreach($commit in $commits){
    $names=git ls-tree -r --name-only $commit
    if($LASTEXITCODE -or ($names -match '(^|/)(node_modules|build|archive|dist|screenshots|test-profile|\.env[^/]*)(/|$)|\.(exe|dll|log|jsonl|db|pfx|key|zip|session)$|^(?!src/assets/).*\.png$')){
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
Add-Type -AssemblyName System.IO.Compression.FileSystem
Test-PublicBytes ([IO.File]::ReadAllBytes((Resolve-Path dist/AIQuota-Setup.exe).Path))
foreach($name in 'AIQuota-win-x64.zip','AIQuota-source.zip','AIQuota-Tester.zip'){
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
Write-Output "History ($($commits.Count) commits), installer and archive path checks passed."
