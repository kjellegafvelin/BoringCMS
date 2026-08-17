param(
    [string] $Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$temporaryRoot = Join-Path ([IO.Path]::GetTempPath()) "boringcms-package-smoke-$([Guid]::NewGuid().ToString('N'))"
$packageRoot = Join-Path $temporaryRoot "packages"
$consumerRoot = Join-Path $temporaryRoot "consumer"
$version = (Select-Xml -Path (Join-Path $repositoryRoot "Directory.Build.props") -XPath "/Project/PropertyGroup/Version" | Select-Object -First 1).Node.InnerText
$packageVersion = "$version-smoke-$([Guid]::NewGuid().ToString('N'))"

function Invoke-Dotnet {
    param([string[]] $Arguments)

    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet command failed with exit code ${LASTEXITCODE}: dotnet $($Arguments -join ' ')"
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

    Invoke-Dotnet @("new", "web", "--framework", "net10.0", "--output", $consumerRoot, "--no-restore")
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

    $consumerProject = Join-Path $consumerRoot "$(Split-Path $consumerRoot -Leaf).csproj"
    Invoke-Dotnet @("add", $consumerProject, "package", "GeekProject.BoringCms", "--version", $packageVersion)
    Invoke-Dotnet @("add", $consumerProject, "package", "GeekProject.BoringCms.Tools", "--version", $packageVersion)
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
