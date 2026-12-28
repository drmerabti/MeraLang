# Builds dist/: the EXE installer, the Pro-unlocked test installer and the .msixbundle.
# Needs Windows, the .NET 10 SDK, the Windows SDK and Inno Setup 6.3+.
param([string]$Version = "1.0.0")

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true
$root = Split-Path $PSScriptRoot -Parent
$build = Join-Path $root "build"
$dist = Join-Path $root "dist"
$project = Join-Path $root "src/MeraLang.App"
$rids = "win-x64", "win-x86", "win-arm64"
Remove-Item $build, $dist -Recurse -Force -ErrorAction SilentlyContinue
New-Item $build, $dist -ItemType Directory | Out-Null

function Publish($edition, $unlocked) {
    foreach ($rid in $rids) {
        dotnet publish $project -c Release -r $rid --self-contained -p:Version=$Version -p:ProUnlocked=$unlocked `
            -p:DebugType=none -p:DebugSymbols=false -o (Join-Path $build "$edition/$rid") | Out-Host
    }
}

Publish "release" "false"
Publish "test" "true"

# The public builds must never carry the unlocked edition.
foreach ($rid in $rids) {
    $text = [Text.Encoding]::Unicode.GetString([IO.File]::ReadAllBytes("$build/release/$rid/MeraLang.dll"))
    if ($text.Contains("MeraLang Test")) { throw "release/$rid was built with ProUnlocked" }
}

$iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
function Installer($edition, $name, $id, $guid, $output) {
    & $iscc "/DAppName=$name" "/DAppVersion=$Version" "/DAppGuid=$guid" "/DRunValue=$id" `
        "/DPublishDir=$build\$edition" "/DOutputDir=$dist" "/DOutputName=$output" "$PSScriptRoot\installer.iss"
}
Installer "release" "MeraLang" "MeraLang" "{{6C8B2F5E-3B1D-4E0A-9C57-2A7D4E91B6F3}" "MeraLang-$Version-Setup"
Installer "test" "MeraLang Test" "MeraLangTest" "{{A1F4C9D2-7E36-4B85-8D0C-5F92E1A3C764}" "MeraLang-$Version-TEST-ProUnlocked-Setup"

$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe" |
    Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
$makeappx = $sdk.FullName
$makepri = Join-Path $sdk.DirectoryName "makepri.exe"

# Partner Center values; set them as repository variables before submitting.
$identity = if ($env:MSIX_IDENTITY_NAME) { $env:MSIX_IDENTITY_NAME } else { "Merabti.MeraLang" }
$publisher = if ($env:MSIX_PUBLISHER) { $env:MSIX_PUBLISHER } else { "CN=Merabti" }
$publisherName = if ($env:MSIX_PUBLISHER_NAME) { $env:MSIX_PUBLISHER_NAME } else { "Merabti" }

$packages = New-Item "$build/msix" -ItemType Directory
foreach ($rid in $rids) {
    $arch = $rid.Substring(4)
    $layout = "$build/layout-$arch"
    Copy-Item "$build/release/$rid" $layout -Recurse
    Copy-Item "$PSScriptRoot/Assets" "$layout/Assets" -Recurse
    (Get-Content "$PSScriptRoot/AppxManifest.xml" -Raw -Encoding utf8).
        Replace("{IDENTITY_NAME}", $identity).Replace("{PUBLISHER}", $publisher).
        Replace("{PUBLISHER_NAME}", $publisherName).Replace("{VERSION}", "$Version.0").Replace("{ARCH}", $arch) |
        Set-Content "$layout/AppxManifest.xml" -Encoding utf8

    # resources.pri lets Windows pick the right icon size and scale.
    $config = "$build/priconfig-$arch.xml"
    & $makepri createconfig /cf $config /dq en-US /o
    [xml]$xml = Get-Content $config
    $split = $xml.resources.SelectSingleNode("packaging")
    if ($split) { [void]$xml.resources.RemoveChild($split) }
    $xml.Save($config)
    & $makepri new /pr $layout /cf $config /mn "$layout/AppxManifest.xml" /of "$layout/resources.pri" /o

    & $makeappx pack /d $layout /p "$packages/MeraLang-$arch.msix" /o
}
& $makeappx bundle /d $packages /p "$dist/MeraLang-$Version.msixbundle" /bv "$Version.0" /o

Get-ChildItem $dist | Format-Table Name, @{ n = "MB"; e = { [math]::Round($_.Length / 1MB, 1) } }
