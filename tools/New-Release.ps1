[CmdletBinding()]
param([string]$OutputDirectory = 'artifacts')

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'Sprzataczka.csproj'
$settings = ([xml](Get-Content -LiteralPath $project -Encoding UTF8 -Raw)).Project.PropertyGroup
$version = [version]$settings.Version
$runtime = $settings.PortableRuntimeVersion
$output = [IO.Path]::GetFullPath([IO.Path]::Combine((Get-Location).ProviderPath, $OutputDirectory))
$publish = Join-Path $root ('obj\publish-' + [Guid]::NewGuid().ToString('N'))
$baseName = 'Sprzataczka'
$displayVersion = if ($version.Build -eq 0) { $version.ToString(2) }
    elseif ($version.Minor -eq 0) { '{0}.{1:00}' -f $version.Major, $version.Build }
    else { $version.ToString(3) }
$zipName = "$baseName-$displayVersion-portable-win-x64.zip"
$inputs = @('DOKUMENTACJA.md', 'LICENSE', 'THIRD-PARTY-NOTICES.txt')

$publishArguments = @(
    'publish', $project, '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
    '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
    "-p:RuntimeFrameworkVersion=$runtime", '-p:ContinuousIntegrationBuild=true', '-p:DebugType=none', '-o', $publish
)
& dotnet @publishArguments
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

$executables = @(Get-ChildItem -LiteralPath $publish -Filter '*.exe' -File)
if ($executables.Count -ne 1 -or $executables[0].VersionInfo.ProductName -ne $baseName -or
    $executables[0].VersionInfo.FileDescription -ne $settings.AssemblyTitle -or
    $executables[0].VersionInfo.CompanyName -ne $settings.Company -or
    $executables[0].VersionInfo.FileVersion -ne "$($version.ToString(3)).0") {
    throw 'The packaged executable has unexpected product or version metadata.'
}
$exe = $executables[0]
[void][IO.Directory]::CreateDirectory($output)
$payload = @($exe.FullName)
foreach ($file in $inputs) { $payload += Join-Path $root $file }
Compress-Archive -LiteralPath $payload -DestinationPath (Join-Path $output $zipName) -CompressionLevel Optimal -Force
Copy-Item -LiteralPath $exe.FullName -Destination (Join-Path $output "$baseName.exe") -Force
foreach ($file in @('LICENSE', 'THIRD-PARTY-NOTICES.txt')) {
    Copy-Item -LiteralPath (Join-Path $root $file) -Destination (Join-Path $output $file) -Force
}

$assets = @("$baseName.exe", $zipName, 'LICENSE', 'THIRD-PARTY-NOTICES.txt')
$checksums = $assets | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash -LiteralPath (Join-Path $output $_)).Hash, $_
}
[IO.File]::WriteAllLines((Join-Path $output 'SHA256SUMS.txt'), [string[]]$checksums, [Text.UTF8Encoding]::new($false))
$checksums
