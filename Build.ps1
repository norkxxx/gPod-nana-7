param([Parameter(Mandatory=$true)][string]$SPT)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path $SPT).Path
Set-Location $PSScriptRoot
if (-not (Test-Path "$root/BepInEx/core/0Harmony.dll") -or -not (Test-Path "$root/EscapeFromTarkov_Data/Managed/UnityEngine.CoreModule.dll")) {
    throw 'Set -SPT to the root of your SPT 4.1.x installation.'
}
New-Item -ItemType Directory -Force -Path refs | Out-Null
if (-not (Test-Path refs/hollowed-4.1.0.dll)) {
    Invoke-WebRequest -UseBasicParsing -Uri 'https://raw.githubusercontent.com/SP-Tushonka/modules/4.1.0/project/Shared/Hollowed/hollowed.dll' -OutFile refs/hollowed-4.1.0.dll
}
if ((Get-FileHash refs/hollowed-4.1.0.dll -Algorithm SHA256).Hash -ne 'E40F6E470CD3C09E827900EFE98BB490920E97CAE962880DCA23DDF2A78E501C') {
    throw 'SPT reference version mismatch'
}
dotnet build Server/gPod.Server.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'Server build failed' }
dotnet build Client/gPod.csproj -c Release "-p:SPT=$root"
if ($LASTEXITCODE -ne 0) { throw 'Client build failed' }
$plugin = 'release/BepInEx/plugins/gPod'
$server = 'release/SPT_Runtime/user/mods/gPod'
New-Item -ItemType Directory -Force -Path $plugin,$server | Out-Null
Copy-Item 'Client/bin/Release/netstandard2.1/gPod.dll','Client/bin/Release/netstandard2.1/TagLibSharp.dll','Assets/face.png','Assets/home-ru.png','Assets/home-en.png','Assets/icon.png','Assets/nana7.mesh' $plugin
Copy-Item 'Server/bin/Release/net10.0/gPod.Server.dll' $server
Copy-Item -Recurse -Force ThirdParty "$plugin/"
Copy-Item 'gPod-README-RU.txt','gPod-README-EN.txt' 'release/'
Write-Output 'Built release/. Your SPT installation was not modified.'
