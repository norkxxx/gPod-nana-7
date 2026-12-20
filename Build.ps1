param([Parameter(Mandatory=$true)][string]$SPT)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path $SPT).Path
Set-Location $PSScriptRoot
if (-not (Test-Path "$root/BepInEx/core/0Harmony.dll") -or -not (Test-Path "$root/EscapeFromTarkov_Data/Managed/UnityEngine.CoreModule.dll")) {
    throw 'Set -SPT to the root of your SPT 4.1.6 installation.'
}
New-Item -ItemType Directory -Force -Path refs | Out-Null
if (-not (Test-Path refs/hollowed.dll)) {
    Invoke-WebRequest -UseBasicParsing -Uri 'https://raw.githubusercontent.com/SP-Tushonka/modules/4.1.6/Shared/Hollowed/hollowed.dll' -OutFile refs/hollowed.dll
}
if ((Get-FileHash refs/hollowed.dll -Algorithm SHA256).Hash -ne '8E29BF643BA75530C82BD749D2814F3A45487257D4E9C544754C46E3A12D532D') {
    throw 'SPT reference version mismatch'
}
dotnet build Server/gPod.Server.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'Server build failed' }
dotnet build Client/gPod.csproj -c Release "-p:SPT=$root"
if ($LASTEXITCODE -ne 0) { throw 'Client build failed' }
$plugin = 'release/BepInEx/plugins/gPod'
$server = 'release/SPT_Runtime/user/mods/gPod'
New-Item -ItemType Directory -Force -Path $plugin,$server | Out-Null
Copy-Item 'Client/bin/Release/netstandard2.1/gPod.dll','Client/bin/Release/netstandard2.1/TagLibSharp.dll','Assets/face.png','Assets/icon.png','Assets/nana7.mesh' $plugin
Copy-Item 'Server/bin/Release/net10.0/gPod.Server.dll' $server
Copy-Item -Recurse -Force ThirdParty "$plugin/"
Copy-Item 'gPod-README-RU.txt','gPod-README-EN.txt' 'release/'
Write-Output 'Built release/. Your SPT installation was not modified.'
