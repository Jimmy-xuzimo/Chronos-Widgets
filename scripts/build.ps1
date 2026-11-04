param([string]$Dotnet='dotnet',[string]$Iscc='',[switch]$SkipInstaller)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
  & $Dotnet run --project tests/ChronosWidgets.Tests -c Release
  if($LASTEXITCODE -ne 0){throw 'Tests failed'}
  & $Dotnet publish src/ChronosWidgets -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -o artifacts/publish
  if($LASTEXITCODE -ne 0){throw 'Publish failed'}
  Copy-Item LICENSE,NOTICE,THIRD_PARTY_NOTICES.md artifacts/publish
  if(!$SkipInstaller){
    if(!$Iscc){$Iscc=(Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source}
    if(!$Iscc){$Iscc="${env:ProgramFiles(x86)}/Inno Setup 6/ISCC.exe"}
    if(!(Test-Path -LiteralPath $Iscc)){throw 'Set -Iscc to the official Inno Setup 6+ compiler'}
    & $Iscc installer/ChronosWidgets.iss
    if($LASTEXITCODE -ne 0){throw 'Installer compilation failed'}
    $package=Get-Item artifacts/ChronosWidgets-1.0.0-win-x64-setup.exe
    $hash=(Get-FileHash $package.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText((Join-Path $root 'artifacts/SHA256SUMS.txt'),"$hash  $($package.Name)`n",[Text.UTF8Encoding]::new($false))
  }
} finally {Pop-Location}
