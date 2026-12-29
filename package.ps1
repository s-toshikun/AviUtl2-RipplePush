$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$binary = (Resolve-Path 'Source/RipplePush.aux2').Path
$version = [Reflection.AssemblyName]::GetAssemblyName($binary).Version.ToString(3)
$revision = [Reflection.AssemblyName]::GetAssemblyName($binary).Version.Revision
$tag = "v$version"
if ($revision -gt 0) {
    $tag += "-beta.$revision"
    $version += "$([char]0x03b2)$revision"
}
if ((Get-Content README.txt -First 1 -Encoding UTF8).Trim() -ne "RipplePush $version") {
    throw 'README.txt and Bridge.il version mismatch'
}
$out = New-Item -ItemType Directory -Force -Path dist
$stage = New-Item -ItemType Directory -Path (Join-Path $out.FullName ([guid]::NewGuid().ToString()))
Copy-Item -LiteralPath @($binary,'README.txt','LICENSE.txt','Panel.png','Quick.png') -Destination $stage.FullName
$hash = (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  RipplePush.aux2" | Set-Content "$stage/SHA256SUMS.txt" -Encoding ascii
$zip = "RipplePush-$tag.zip"
Compress-Archive -Path "$stage/*" -DestinationPath "dist/$zip" -Force
$zipHash = (Get-FileHash "dist/$zip" -Algorithm SHA256).Hash.ToLowerInvariant()
"$zipHash  $zip" | Set-Content dist/SHA256SUMS.txt -Encoding ascii
if ($env:GITHUB_OUTPUT) {
    "tag=$tag" | Add-Content $env:GITHUB_OUTPUT -Encoding utf8
    "archive=dist/$zip" | Add-Content $env:GITHUB_OUTPUT -Encoding utf8
}
Write-Output "$zip  $zipHash"
