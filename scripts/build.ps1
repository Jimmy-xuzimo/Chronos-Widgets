param([string]$Dotnet='dotnet',[string]$Iscc='',[string]$Python='python',[switch]$SkipInstaller,[switch]$SkipTests)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
  & $Python scripts/check_desktop_design.py
  if($LASTEXITCODE -ne 0){throw 'Desktop design check failed'}
  if(!$SkipTests){
    & $Dotnet run --project tests/ChronosWidgets.Tests -c Release
    if($LASTEXITCODE -ne 0){throw 'Tests failed'}
  }
  & $Dotnet publish src/ChronosWidgets -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -o artifacts/publish
  if($LASTEXITCODE -ne 0){throw 'Publish failed'}
  Copy-Item LICENSE,NOTICE,THIRD_PARTY_NOTICES.md artifacts/publish
  $runtime=Get-Content artifacts/publish/ChronosWidgets.runtimeconfig.json -Raw | ConvertFrom-Json
  $packages=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $env:USERPROFILE '.nuget/packages'}
  foreach($framework in $runtime.runtimeOptions.includedFrameworks){
    $package=Join-Path $packages ($framework.name.ToLowerInvariant()+'.runtime.win-x64/'+$framework.version)
    $destination=Join-Path $root ('artifacts/publish/licenses/'+$framework.name)
    New-Item -ItemType Directory -Path $destination -Force | Out-Null
    $notices=Get-ChildItem -LiteralPath $package -File | Where-Object {$_.Name -match '^(LICENSE|THIRD.?PARTY.?NOTICES)'}
    if(!$notices){throw "Missing framework license: $($framework.name)"}
    $notices | Copy-Item -Destination $destination
  }
  if(!$SkipInstaller){
    if(!$Iscc){$Iscc=(Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source}
    if(!$Iscc){$Iscc="${env:ProgramFiles(x86)}/Inno Setup 6/ISCC.exe"}
    if(!(Test-Path -LiteralPath $Iscc)){throw 'Set -Iscc to the official Inno Setup 6+ compiler'}
    $innoLicense=Join-Path (Split-Path $Iscc) 'license.txt'
    if(Test-Path -LiteralPath $innoLicense){Copy-Item -LiteralPath $innoLicense -Destination artifacts/publish/licenses/InnoSetup.txt}
    & $Iscc installer/ChronosWidgets.iss
    if($LASTEXITCODE -ne 0){throw 'Installer compilation failed'}
    $package=Get-Item artifacts/ChronosWidgets-1.2.0-win-x64-setup.exe
    $hash=(Get-FileHash $package.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText((Join-Path $root 'artifacts/SHA256SUMS.txt'),"$hash  $($package.Name)`n",[Text.UTF8Encoding]::new($false))
  }
} finally {Pop-Location}
