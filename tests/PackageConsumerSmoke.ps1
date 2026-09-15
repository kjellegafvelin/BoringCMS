param(
    [string] $Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$temporaryRoot = Join-Path ([IO.Path]::GetTempPath()) "boringcms-package-smoke-$([Guid]::NewGuid().ToString('N'))"
$packageRoot = Join-Path $temporaryRoot "packages"
$consumerRoot = Join-Path $temporaryRoot "consumer (diagnostics)"
$version = (Select-Xml -Path (Join-Path $repositoryRoot "Directory.Build.props") -XPath "/Project/PropertyGroup/Version" | Select-Object -First 1).Node.InnerText
$packageVersion = "$version-smoke-$([Guid]::NewGuid().ToString('N'))"

function Invoke-Dotnet {
    param([string[]] $Arguments)

    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet command failed with exit code ${LASTEXITCODE}: dotnet $($Arguments -join ' ')"
    }
}

function Invoke-DotnetCaptured {
    param([string[]] $Arguments)

    $startInfo = [Diagnostics.ProcessStartInfo]::new("dotnet")
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.StandardOutputEncoding = [Text.UTF8Encoding]::new($false)
    $startInfo.StandardErrorEncoding = [Text.UTF8Encoding]::new($false)
    foreach ($argument in $Arguments) {
        $startInfo.ArgumentList.Add($argument)
    }
    $process = [Diagnostics.Process]::Start($startInfo)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        $process.WaitForExit()
        return [pscustomobject]@{ ExitCode = $process.ExitCode; Stdout = $stdout.GetAwaiter().GetResult(); Stderr = $stderr.GetAwaiter().GetResult() }
    }
    finally {
        $process.Dispose()
    }
}

try {
    New-Item -ItemType Directory -Force -Path $packageRoot | Out-Null
    Invoke-Dotnet @(
        "pack",
        (Join-Path $repositoryRoot "src/GeekProject.BoringCms/GeekProject.BoringCms.csproj"),
        "--configuration", $Configuration,
        "--output", $packageRoot,
        "-p:PackageVersion=$packageVersion",
        "--no-restore"
    )
    Invoke-Dotnet @(
        "pack",
        (Join-Path $repositoryRoot "src/GeekProject.BoringCms.Tools/GeekProject.BoringCms.Tools.csproj"),
        "--configuration", $Configuration,
        "--output", $packageRoot,
        "-p:PackageVersion=$packageVersion",
        "--no-restore"
    )

    Invoke-Dotnet @("new", "web", "--name", "Consumer", "--framework", "net10.0", "--output", $consumerRoot, "--no-restore")
    $nugetConfig = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
        <add key="local" value="$packageRoot" />
        <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
"@
    Set-Content -Path (Join-Path $consumerRoot "NuGet.Config") -Value $nugetConfig
    New-Item -ItemType Directory -Force -Path (Join-Path $consumerRoot "content/docs/assets") | Out-Null
    Set-Content -Path (Join-Path $consumerRoot "content/docs/index.md") -Value "---`ntitle: Consumer Docs`n---`n![asset](assets/note.txt)"
    Set-Content -Path (Join-Path $consumerRoot "content/docs/assets/note.txt") -Value "asset"

    $consumerProject = Join-Path $consumerRoot "Consumer.csproj"
    Invoke-Dotnet @("add", $consumerProject, "package", "GeekProject.BoringCms", "--version", $packageVersion)
    Invoke-Dotnet @("add", $consumerProject, "package", "GeekProject.BoringCms.Tools", "--version", $packageVersion)

    $toolRoot = Join-Path $temporaryRoot "unpacked-tools"
    [IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $packageRoot "GeekProject.BoringCms.Tools.$packageVersion.nupkg"), $toolRoot)
    $tool = Join-Path $toolRoot "tools/net10.0/GeekProject.BoringCms.Tools.dll"
    if (-not (Test-Path $tool)) { throw "Packed tool assembly is missing: $tool" }
    $markdown = Join-Path $consumerRoot "content/docs/caf$([char]0x00e9).md"
    Set-Content $markdown "---`ntitle: Test`n`tdraft: false`n---`nBody"
    $expectedDiagnostic = "${markdown}(3,1): error BCG001:"
    $result = Invoke-DotnetCaptured @($tool, "--content-root", $consumerRoot)
    if ($result.ExitCode -ne 1 -or -not $result.Stderr.Contains($expectedDiagnostic) -or $result.Stderr.Contains(" at ")) {
        throw "Unexpected CLI YAML failure: $($result | ConvertTo-Json -Compress)"
    }
    $result = Invoke-DotnetCaptured @($tool, "--content-root", $consumerRoot, "--verbose")
    if ($result.ExitCode -ne 1 -or -not $result.Stdout.Contains("YamlDotNet.Core.SyntaxErrorException")) {
        throw "Verbose CLI diagnostics omitted original exception details."
    }
    foreach ($argument in @("--unknown", "--content-root")) {
        $result = Invoke-DotnetCaptured @($tool, $argument)
        if ($result.ExitCode -ne 2 -or -not $result.Stderr.Contains("error BCG004:")) {
            throw "Unexpected CLI usage failure: $($result | ConvertTo-Json -Compress)"
        }
    }
    $sdkResult = Invoke-DotnetCaptured @("msbuild", $consumerProject, "-getProperty:MSBuildBinPath")
    if ($sdkResult.ExitCode -ne 0) { throw "Could not locate MSBuild for binary log verification." }
    $sdkDirectory = $sdkResult.Stdout.Trim()
    Add-Type -Path (Join-Path $sdkDirectory "Microsoft.Build.Framework.dll")
    Add-Type -Path (Join-Path $sdkDirectory "Microsoft.Build.dll")
    foreach ($force in @("true", "false", "false")) {
        $binaryLog = Join-Path $temporaryRoot "diagnostics.binlog"
        $result = Invoke-DotnetCaptured @("build", $consumerProject, "--configuration", $Configuration, "--no-restore", "-p:CmsRebuild=$force", "-bl:$binaryLog")
        $output = $result.Stdout + $result.Stderr
        if ($result.ExitCode -eq 0 -or -not $output.Contains($expectedDiagnostic) -or $output.Contains("Unhandled exception")) {
            throw "MSBuild did not report the expected source diagnostic: $output"
        }
        $errors = [Collections.Generic.List[Microsoft.Build.Framework.BuildErrorEventArgs]]::new()
        $replay = [Microsoft.Build.Logging.BinaryLogReplayEventSource]::new()
        $handler = [Microsoft.Build.Framework.BuildErrorEventHandler] { param($sender, $eventArgs) $errors.Add($eventArgs) }
        $replay.add_ErrorRaised($handler)
        $replay.Replay($binaryLog)
        $replay.remove_ErrorRaised($handler)
        $diagnostics = @($errors | Where-Object Code -eq "BCG001")
        if ($diagnostics.Count -ne 1 -or $diagnostics[0].File -ne $markdown -or $diagnostics[0].LineNumber -ne 3 -or $diagnostics[0].ColumnNumber -ne 1) {
            throw "MSBuild did not log exactly one structured BCG001 with the correct file, line and column."
        }
        if (Test-Path (Join-Path $consumerRoot "site.db")) { throw "Failed build left an incremental output database." }
    }
    Set-Content $markdown "---`ntitle: Test`ndraft: maybe`n---"
    $result = Invoke-DotnetCaptured @($tool, "--content-root", $consumerRoot)
    if ($result.ExitCode -ne 1 -or -not $result.Stderr.Contains("error BCG002:")) { throw "Metadata failure was not reported." }
    Remove-Item $markdown
    $result = Invoke-DotnetCaptured @($tool, "--content-root", $consumerRoot, "--wwwroot", "content/docs/index.md")
    if ($result.ExitCode -ne 1 -or -not $result.Stderr.Contains("error BCG003:")) { throw "I/O failure was not reported." }
    $result = Invoke-DotnetCaptured @($tool, "--content-root", $consumerRoot)
    if ($result.ExitCode -ne 0 -or $result.Stderr) { throw "Valid CLI compilation failed: $($result | ConvertTo-Json -Compress)" }
    Remove-Item (Join-Path $consumerRoot "site.db")
    Invoke-Dotnet @("build", $consumerProject, "--configuration", $Configuration, "--no-restore")

    $outputRoot = Join-Path $consumerRoot "bin/$Configuration/net10.0"
    $expectedFiles = @(
        (Join-Path $consumerRoot "site.db"),
        (Join-Path $consumerRoot "wwwroot/assets/docs/note.txt"),
        (Join-Path $outputRoot "site.db"),
        (Join-Path $outputRoot "wwwroot/assets/docs/note.txt")
    )
    foreach ($expectedFile in $expectedFiles) {
        if (-not (Test-Path $expectedFile)) {
            throw "Expected package consumer output was not created: $expectedFile"
        }
    }

    foreach ($runtimeLeak in @("GeekProject.BoringCms.Tools.dll", "Markdig.dll", "YamlDotNet.dll")) {
        if (Test-Path (Join-Path $outputRoot $runtimeLeak)) {
            throw "Build-time dependency leaked into application output: $runtimeLeak"
        }
    }

    Remove-Item (Join-Path $consumerRoot "site.db") -Force
    Remove-Item (Join-Path $consumerRoot "wwwroot") -Recurse -Force
    Remove-Item (Join-Path $consumerRoot "bin") -Recurse -Force
    Invoke-Dotnet @("publish", $consumerProject, "--configuration", $Configuration, "--no-restore")

    $publishRoot = Join-Path $consumerRoot "bin/$Configuration/net10.0/publish"
    foreach ($runtimeLeak in @("GeekProject.BoringCms.Tools.dll", "Markdig.dll", "YamlDotNet.dll")) {
        if (Test-Path (Join-Path $publishRoot $runtimeLeak)) { throw "Build-time dependency leaked into publish: $runtimeLeak" }
    }
    foreach ($expectedFile in @(
        (Join-Path $publishRoot "site.db"),
        (Join-Path $publishRoot "wwwroot/assets/docs/note.txt")
    )) {
        if (-not (Test-Path $expectedFile)) {
            throw "Expected package consumer publish output was not created: $expectedFile"
        }
    }

    Write-Output "Package consumer smoke test passed."
}
finally {
    if (Test-Path $temporaryRoot) {
        Remove-Item $temporaryRoot -Recurse -Force
    }
}
