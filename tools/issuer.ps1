# Run locally as the publisher. Never distribute the vault or load it in CI.
[CmdletBinding(DefaultParameterSetName='Issue')]
param(
 [ValidateSet('license','release')][string]$Role='license',
 [Parameter(Mandatory,ParameterSetName='Init')][switch]$Initialize,
 [Parameter(Mandatory,ParameterSetName='Issue')][string]$Machine,
 [Parameter(Mandatory,ParameterSetName='Build')][switch]$SignBuild,
 [Parameter(Mandatory,ParameterSetName='Release')][switch]$SignRelease,
 [Parameter(Mandatory,ParameterSetName='Backup')][string]$Backup,
 [Parameter(Mandatory,ParameterSetName='Restore')][string]$Restore
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$vault=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Qrow-Issuer'
if($SignBuild -or $SignRelease){$Role='release'}
if($Machine -and $Role -ne 'license'){throw 'Wrong signing role'}
$file=Join-Path $vault (@{license='signing-v1.dpapi';release='release-v1.dpapi'}[$Role])
$public=Join-Path $root (@{license='src/issuer.pub';release='src/release.pub'}[$Role])
$entropy=[Text.Encoding]::ASCII.GetBytes(@{license='Qrow/Issuer/1';release='Qrow/Release/1'}[$Role])
$ec=[Security.Cryptography.ECDsaCng]::new(256)
function Write-NewFile([string]$Path,[byte[]]$Bytes){
 $stream=[IO.File]::Open($Path,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
 try{$stream.Write($Bytes);$stream.Flush($true)}finally{$stream.Dispose()}
}
function Get-Signature([string]$Message){
 $sig=$ec.SignData([Text.Encoding]::ASCII.GetBytes($Message),[Security.Cryptography.HashAlgorithmName]::SHA256)
 [Convert]::ToBase64String($sig).TrimEnd('=').Replace('+','-').Replace('/','_')
}
try{
 if($Initialize -or $Restore){
  if(Test-Path -LiteralPath $file){throw 'Issuer already exists. Refusing to replace it.'}
  if($Restore){
   $pass=Read-Host 'Backup password' -MaskInput
   $n=0;$ec.ImportEncryptedPkcs8PrivateKey($pass,[IO.File]::ReadAllBytes($Restore),[ref]$n)
  }
  if(!(Test-Path -LiteralPath $vault)){
   New-Item -ItemType Directory -Path $vault|Out-Null
  }
  if((Get-Item -LiteralPath $vault).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Invalid vault'}
  $sid=[Security.Principal.WindowsIdentity]::GetCurrent().User
  $acl=[Security.AccessControl.DirectorySecurity]::new()
  $acl.SetAccessRuleProtection($true,$false)
  $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($sid,'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
  $dir=[IO.DirectoryInfo]::new($vault)
  if([IO.FileSystemAclExtensions]::GetAccessControl($dir).GetSecurityDescriptorSddlForm('Access') -ne $acl.GetSecurityDescriptorSddlForm('Access')){
   [IO.FileSystemAclExtensions]::SetAccessControl($dir,$acl)
  }
  $der=$ec.ExportPkcs8PrivateKey()
  $cipher=[Security.Cryptography.ProtectedData]::Protect($der,$entropy,'CurrentUser')
  $pub=[Convert]::ToBase64String($ec.Key.Export([Security.Cryptography.CngKeyBlobFormat]::EccPublicBlob))
  if((Test-Path -LiteralPath $public) -and $pub -cne (Get-Content $public -Raw).Trim()){throw 'Wrong signing key'}
  Write-NewFile $file $cipher
  if($Initialize){$pub}
  return
 }
 $der=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($file),$entropy,'CurrentUser')
 $n=0;$ec.ImportPkcs8PrivateKey($der,[ref]$n)
 $pub=[Convert]::ToBase64String($ec.Key.Export([Security.Cryptography.CngKeyBlobFormat]::EccPublicBlob))
 if($pub -cne (Get-Content $public -Raw).Trim()){throw 'Wrong signing key'}
 if($Backup){
  $pass=Read-Host 'New backup password (at least 16 characters)' -MaskInput
  if($pass.Length -lt 16 -or $pass -cne (Read-Host 'Repeat password' -MaskInput)){throw 'Password check failed'}
  $pbe=[Security.Cryptography.PbeParameters]::new('Aes256Cbc',[Security.Cryptography.HashAlgorithmName]::SHA256,600000)
  Write-NewFile $Backup $ec.ExportEncryptedPkcs8PrivateKey($pass,$pbe)
 }elseif($SignBuild){
  $exe="$root/dist/Qrow/Qrow.exe"
  $hash=(Get-FileHash -LiteralPath $exe).Hash
  [IO.File]::WriteAllText("$root/dist/Qrow/Qrow.channel",(Get-Signature "Qrow/build/1/$hash"),[Text.Encoding]::ASCII)
 }elseif($SignRelease){
  $exe="$root/dist/Qrow-Setup.exe"
  $tag='v'+[Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion
  $hash=(Get-FileHash -LiteralPath $exe).Hash
  $length=(Get-Item $exe).Length
  '<!-- Qrow-Update '+(Get-Signature "Qrow/update/1/$tag/$length/$hash")+' -->'
 }else{
  $id=$Machine.Trim().ToUpperInvariant()
  if($id -cnotmatch '^Q[HW]1(-[0-9A-F]{6}){5}$'){throw 'Invalid machine code'}
  'Q1.'+(Get-Signature "Qrow/lifetime/1/$id")
 }
}finally{
 if($der){[Array]::Clear($der,0,$der.Length)}
 $pass=$null
 $ec.Dispose()
}
