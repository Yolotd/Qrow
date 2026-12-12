$ErrorActionPreference='Stop'
$src=Join-Path $PSScriptRoot '../src/assets'
$dest=Join-Path $PSScriptRoot 'public'
$pkg=Join-Path $PSScriptRoot '../dist/Qrow-Setup.exe'
if(!(Test-Path -LiteralPath $pkg -PathType Leaf)){throw 'Build Qrow-Setup.exe first.'}
$digest=(Get-FileHash -LiteralPath $pkg -Algorithm SHA256).Hash.ToLowerInvariant()
$size=([double](Get-Item -LiteralPath $pkg).Length/1MB).ToString('0.00',[cultureinfo]::InvariantCulture)
$assetDir=Join-Path $dest 'assets'
New-Item -ItemType Directory -Force -Path $assetDir | Out-Null
foreach($item in 'gemini-color.png','cursor.png'){
$retired=Join-Path $assetDir $item
if(Test-Path -LiteralPath $retired -PathType Leaf){Remove-Item -LiteralPath $retired}
}
foreach($asset in 'app.png','codex-color.png','antigravity-color.png','claude-color.png','deepseek-color.png','githubcopilot.png','grok.png','kimi-color.png','zhipu-color.png','minimax-color.png','LICENSE-Lobe.txt'){
    Copy-Item -LiteralPath (Join-Path $src $asset) -Destination $assetDir
}
foreach($file in 'index.html','site.css','site.js','sky.svg','silk.svg'){
    $body=Get-Content -Raw -Encoding utf8 -LiteralPath (Join-Path $PSScriptRoot $file)
    if($file -eq 'index.html'){
        $body=$body.Replace('<details id="verify" hidden>', '<details id="verify">').Replace('<code id="digest"></code>', "<code id=`"digest`">$digest</code>").Replace('核对 SHA-256', "$size MiB · 核对 SHA-256")
        if(!$body.Contains($digest)){throw 'Missing installer checksum in website'}
    }
    $body.Replace('../src/assets/','assets/').Replace('../dist/Qrow-Setup.exe','Qrow-Setup.exe') | Set-Content -LiteralPath (Join-Path $dest $file) -Encoding utf8 -NoNewline
}
Copy-Item -LiteralPath $pkg -Destination $dest
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../LICENSE') -Destination (Join-Path $dest 'LICENSE.txt')
if($digest -ne (Get-FileHash (Join-Path $dest 'Qrow-Setup.exe')).Hash){throw 'Installer mismatch'}
Write-Output "Website ready at $dest"
