<#
.SYNOPSIS
  DukeBox の MSI インストーラーを作成する。

.DESCRIPTION
  - DukeBox を ReleaseUnpackaged 構成 (WindowsPackageType=None, Windows App SDK 同梱) で publish する。
  - WiX Toolset v5 で MSI を作成する。
  - MSIX 作成 (Release / Packaged 構成) には影響しない。

.EXAMPLE
  .\installer\build-msi.ps1
  .\installer\build-msi.ps1 -Platform ARM64
  .\installer\build-msi.ps1 -Platform x64 -Version 0.2.0.0
#>
[CmdletBinding()]
param(
	[ValidateSet('x64', 'x86', 'ARM64')]
	[string]$Platform = 'x64',

	[string]$Configuration = 'ReleaseUnpackaged',

	# 省略時は Package.appxmanifest の Identity Version を使用 (MSIX とバージョンを揃える)
	[string]$Version,

	[string]$WixVersion = '5.0.2'
)

$ErrorActionPreference = 'Stop'

function Invoke-Checked {
	param([scriptblock]$Command, [string]$What)
	& $Command
	if ($LASTEXITCODE -ne 0) { throw "$What に失敗しました (exit code: $LASTEXITCODE)" }
}

# ---- パス設定 ----
$root       = Split-Path -Parent $PSScriptRoot
$project    = Join-Path $root 'DukeBox\DukeBox.csproj'
$manifest   = Join-Path $root 'DukeBox\Package.appxmanifest'
$wxs        = Join-Path $PSScriptRoot 'DukeBox.wxs'
$rid        = "win-$($Platform.ToLower())"
$outRoot    = Join-Path $PSScriptRoot 'out'
$publishDir = Join-Path $outRoot "$rid\publish"

# ---- バージョン ----
if (-not $Version) {
	[xml]$xml = Get-Content -LiteralPath $manifest -Encoding UTF8
	$Version = $xml.Package.Identity.Version
}
Write-Host "Version       : $Version"
Write-Host "Platform      : $Platform ($rid)"
Write-Host "Configuration : $Configuration"

# ---- WiX ツールの準備 ----
$toolsPath = Join-Path $env:USERPROFILE '.dotnet\tools'
if ($env:PATH -notlike "*$toolsPath*") { $env:PATH += ";$toolsPath" }

if (-not (Get-Command wix -ErrorAction SilentlyContinue)) {
	Write-Host "WiX Toolset $WixVersion をインストールします..."
	Invoke-Checked { dotnet tool install --global wix --version $WixVersion } 'WiX のインストール'
}
Invoke-Checked { wix extension add -g "WixToolset.UI.wixext/$WixVersion" } 'WiX UI 拡張の追加'

# ---- publish ----
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

Write-Host "`n=== dotnet publish ($Configuration) ==="
Invoke-Checked {
	dotnet publish $project `
		-c $Configuration `
		-r $rid `
		-o $publishDir `
		-p:Platform=$Platform
} 'dotnet publish'

if (-not (Test-Path (Join-Path $publishDir 'DukeBox.exe'))) {
	throw "DukeBox.exe が publish 出力に見つかりません: $publishDir"
}

# ---- MSI 作成 ----
$arch = @{ x64 = 'x64'; x86 = 'x86'; ARM64 = 'arm64' }[$Platform]
$msi  = Join-Path $outRoot "DukeBox-$Version-$Platform.msi"

Write-Host "`n=== wix build ==="
Invoke-Checked {
	wix build $wxs `
		-arch $arch `
		-ext WixToolset.UI.wixext `
		-culture ja-JP `
		-d "PublishDir=$publishDir" `
		-d "Version=$Version" `
		-o $msi
} 'wix build'

Write-Host "`n作成完了: $msi" -ForegroundColor Green
