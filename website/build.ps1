param([switch]$Published)
$ErrorActionPreference='Stop'
$src=Join-Path $PSScriptRoot '../src/assets'
$dest=Join-Path $PSScriptRoot 'public'
$pkg=Join-Path $PSScriptRoot '../dist/Qrow-Setup.exe'
if($Published){
    $release=Invoke-RestMethod 'https://api.github.com/repos/Yolotd/Qrow/releases/latest'
    $asset=@($release.assets|Where-Object name -CEQ 'Qrow-Setup.exe')
    $tag=$release.tag_name
    if($release.draft -or $release.prerelease -or $tag -cnotmatch '^v[0-9]+(\.[0-9]+){1,3}$' -or $asset.Count -ne 1){throw 'Invalid release'}
    $pkg=Join-Path $PSScriptRoot '../build/website-release.exe'
    Invoke-WebRequest "https://github.com/Yolotd/Qrow/releases/download/$tag/Qrow-Setup.exe" -OutFile $pkg
    $hash=(Get-FileHash $pkg).Hash
    $bytes=(Get-Item $pkg).Length
    if($asset[0].digest -ne "sha256:$hash" -or $asset[0].size -ne $bytes){throw 'Release hash mismatch'}
    if($tag -ceq 'v1.0'){
        if($hash -ne '8DB06EE44F916FE059F0F17465FD87FBA9598AFC3169A07BDD14659E0E2B1EEE'){throw 'Unknown legacy build'}
    }else{
        if($release.body -cnotmatch '<!-- Qrow-Update ([A-Za-z0-9_-]{86}) -->'){throw 'Unsigned release'}
        $proof=[Convert]::FromBase64String($Matches[1].Replace('-','+').Replace('_','/')+'==')
        $blob=[Convert]::FromBase64String((Get-Content "$src/../release.pub" -Raw).Trim())
        $pub=[Security.Cryptography.CngKey]::Import($blob,[Security.Cryptography.CngKeyBlobFormat]::EccPublicBlob)
        $ec=[Security.Cryptography.ECDsaCng]::new($pub)
        try{
            if(!$ec.VerifyData([Text.Encoding]::ASCII.GetBytes("Qrow/update/1/$tag/$bytes/$hash"),$proof,[Security.Cryptography.HashAlgorithmName]::SHA256)){throw 'Invalid update proof'}
        }finally{$ec.Dispose();$pub.Dispose()}
    }
}
if(!(Test-Path -LiteralPath $pkg -PathType Leaf)){throw 'Build Qrow-Setup.exe first.'}
$digest=(Get-FileHash -LiteralPath $pkg -Algorithm SHA256).Hash.ToLowerInvariant()
$size=([double](Get-Item -LiteralPath $pkg).Length/1MB).ToString('0.00',[cultureinfo]::InvariantCulture)
$assetDir=Join-Path $dest 'assets'
New-Item -ItemType Directory -Force -Path $assetDir | Out-Null
foreach($item in 'sky.svg','silk.svg'){
    $retired=Join-Path $dest $item
    if(Test-Path -LiteralPath $retired -PathType Leaf){Remove-Item -LiteralPath $retired}
}
foreach($item in 'gemini-color.png','cursor.png'){
$retired=Join-Path $assetDir $item
if(Test-Path -LiteralPath $retired -PathType Leaf){Remove-Item -LiteralPath $retired}
}
foreach($asset in 'app.png','codex-color.png','antigravity-color.png','claude-color.png','deepseek-color.png','githubcopilot.png','grok.png','kimi-color.png','zhipu-color.png','minimax-color.png','LICENSE-Lobe.txt'){
    Copy-Item -LiteralPath (Join-Path $src $asset) -Destination $assetDir
}
$mediaDir=Join-Path $dest 'media'
New-Item -ItemType Directory -Force -Path $mediaDir | Out-Null
foreach($file in 'dawn.webp','poster.webp','qrow.mp4'){
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "media/$file") -Destination $mediaDir -Force
}
foreach($file in 'index.html','site.css','site.js'){
    $body=Get-Content -Raw -Encoding utf8 -LiteralPath (Join-Path $PSScriptRoot $file)
    if($file -eq 'index.html'){
        $body=$body.Replace('Qrow 1.0 ·',('Qrow '+[Diagnostics.FileVersionInfo]::GetVersionInfo($pkg).ProductVersion+' ·'))
        $body=$body.Replace('<details id="verify" hidden>', '<details id="verify">').Replace('<code id="digest"></code>', "<code id=`"digest`">$digest</code>").Replace('核对 SHA-256', "$size MiB · 核对 SHA-256")
        if(!$body.Contains($digest)){throw 'Missing installer checksum in website'}
    }
    $body.Replace('../src/assets/','assets/').Replace('../dist/Qrow-Setup.exe','Qrow-Setup.exe') | Set-Content -LiteralPath (Join-Path $dest $file) -Encoding utf8 -NoNewline
}
Copy-Item -LiteralPath $pkg -Destination (Join-Path $dest 'Qrow-Setup.exe') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../LICENSE') -Destination (Join-Path $dest 'LICENSE.txt')
if($digest -ne (Get-FileHash (Join-Path $dest 'Qrow-Setup.exe')).Hash){throw 'Installer mismatch'}
Write-Output "Website ready at $dest"
