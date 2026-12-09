param(
	[Parameter(Mandatory = $true)]
	[string] $PublishDirectory
)

$ErrorActionPreference = 'Stop'
$publishPath = [System.IO.Path]::GetFullPath($PublishDirectory)
$appPath = Join-Path $publishPath 'EplStudio.App.exe'
$compilerHostPath = Join-Path $publishPath 'compilerhost\EplStudio.CompilerHost.exe'

foreach ($requiredFile in @($appPath, $compilerHostPath)) {
	if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
		throw "发布包缺少必需文件：$requiredFile"
	}
}

$profileRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("EplStudio-startup-smoke-" + [guid]::NewGuid().ToString('N'))
$localAppData = Join-Path $profileRoot 'LocalAppData'
$appData = Join-Path $profileRoot 'RoamingAppData'
New-Item -ItemType Directory -Path $localAppData, $appData | Out-Null

try {
	foreach ($launchNumber in 1..2) {
		$startInfo = [System.Diagnostics.ProcessStartInfo]::new($appPath)
		$startInfo.WorkingDirectory = $publishPath
		$startInfo.UseShellExecute = $false
		$startInfo.RedirectStandardOutput = $true
		$startInfo.RedirectStandardError = $true
		$startInfo.EnvironmentVariables['LOCALAPPDATA'] = $localAppData
		$startInfo.EnvironmentVariables['APPDATA'] = $appData
		$process = [System.Diagnostics.Process]::Start($startInfo)
		if ($null -eq $process) {
			throw "第 $launchNumber 次启动未能创建 IDE 进程。"
		}

		try {
			$windowReady = $false
			$deadline = [DateTime]::UtcNow.AddSeconds(30)
			while ([DateTime]::UtcNow -lt $deadline) {
				$process.Refresh()
				if ($process.HasExited) {
					$stdout = $process.StandardOutput.ReadToEnd()
					$stderr = $process.StandardError.ReadToEnd()
					throw "第 $launchNumber 次启动后 IDE 退出，退出代码 $($process.ExitCode)。`n$stdout`n$stderr"
				}
				if ($process.MainWindowHandle -ne [IntPtr]::Zero) {
					$windowReady = $true
					break
				}
				Start-Sleep -Milliseconds 250
			}

			if (-not $windowReady) {
				throw "第 $launchNumber 次启动后 30 秒内未出现主窗口。"
			}

			if (-not $process.CloseMainWindow() -or -not $process.WaitForExit(10000)) {
				Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
				throw "第 $launchNumber 次启动的 IDE 无法正常关闭。"
			}
			if ($process.ExitCode -ne 0) {
				$stdout = $process.StandardOutput.ReadToEnd()
				$stderr = $process.StandardError.ReadToEnd()
				throw "第 $launchNumber 次启动正常关闭后退出代码为 $($process.ExitCode)。`n$stdout`n$stderr"
			}
		}
		finally {
			if (-not $process.HasExited) {
				Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
			}
			$process.Dispose()
		}
	}

	Write-Host '发布包检查通过：应用和编译器宿主文件齐全，干净配置目录下连续两次启动并正常关闭成功。'
}
finally {
	Remove-Item -LiteralPath $profileRoot -Recurse -Force -ErrorAction SilentlyContinue
}
