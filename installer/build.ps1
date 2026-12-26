# Builds the installer into artifacts\. Needs only the .NET SDK; everything else is downloaded and verified.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$root = Split-Path $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$downloads = Join-Path $artifacts 'downloads'
$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup.Version

function Get-VerifiedFile($Url, $Name, $Sha256) {
    $path = Join-Path $downloads $Name
    if (-not (Test-Path $path)) { Invoke-WebRequest -UseBasicParsing $Url -OutFile $path }
    if ((Get-FileHash $path).Hash -ne $Sha256) { throw "$path is not the expected file." }
    $path
}

function Publish-Project($Name, $Output) {
    # An earlier build must not leave files behind.
    if (Test-Path $Output) { Remove-Item -Recurse -Force $Output }
    dotnet publish "$root\src\$Name" -c Release -r win-x64 --self-contained --artifacts-path "$artifacts\build" -o $Output `
        -p:DebugType=none -p:SatelliteResourceLanguages=pt-BR | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "$Name could not be published." }
}

New-Item -ItemType Directory -Force $downloads | Out-Null
$pawnIo = Get-VerifiedFile 'https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe' `
    'PawnIO_setup-2.2.0.exe' '1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032'
$innoSetup = Get-VerifiedFile 'https://api.nuget.org/v3-flatcontainer/tools.innosetup/7.1.1/tools.innosetup.7.1.1.nupkg' `
    'innosetup-7.1.1.zip' '116cc1548c861f2f9bb9aef9b3017ed834e49804b6435853a8b6ba2e8f76ba67'
Expand-Archive $innoSetup "$downloads\innosetup-7.1.1" -Force

Publish-Project 'Ch690.App' "$artifacts\programa"
Publish-Project 'Ch690.SensorReader' "$artifacts\sensores"

& "$downloads\innosetup-7.1.1\tools\ISCC.exe" /Qp "/O$artifacts" "/DVersion=$version" "/DProgramDir=$artifacts\programa" `
    "/DSensorsDir=$artifacts\sensores" "/DPawnIoSetup=$pawnIo" "$PSScriptRoot\Ch690Lcd.iss"
if ($LASTEXITCODE -ne 0) { throw 'The installer could not be built.' }

Get-FileHash "$artifacts\CH690-LCD-$version.exe" | Format-List Path, Hash
