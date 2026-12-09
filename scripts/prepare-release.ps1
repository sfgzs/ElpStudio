param(
	[Parameter(Mandatory = $true)]
	[string] $PublishDirectory,
	[Parameter(Mandatory = $true)]
	[string] $CompilerHostDirectory
)

$ErrorActionPreference = 'Stop'
$publishPath = [System.IO.Path]::GetFullPath($PublishDirectory)
$compilerHostPath = [System.IO.Path]::GetFullPath($CompilerHostDirectory)
$hostDestination = Join-Path $publishPath 'compilerhost'
if (-not (Test-Path -LiteralPath $publishPath -PathType Container)) {
	throw "IDE 发布目录不存在：$publishPath"
}
if (-not (Test-Path -LiteralPath $compilerHostPath -PathType Container)) {
	throw "编译器宿主发布目录不存在：$compilerHostPath"
}

New-Item -ItemType Directory -Path $hostDestination -Force | Out-Null
Copy-Item -Path (Join-Path $compilerHostPath '*') -Destination $hostDestination -Recurse -Force
& (Join-Path $PSScriptRoot 'verify-published-app.ps1') -PublishDirectory $publishPath
