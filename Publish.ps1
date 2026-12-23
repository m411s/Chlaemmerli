#Requires -Version 5.1
<#
.SYNOPSIS
    Baut Chlämmerli als eigenständige Einzeldatei für Windows x64, Linux x64 und macOS (Apple Silicon und Intel).
.DESCRIPTION
    Windows:  Chlaemmerli-win-x64.zip mit Chlaemmerli.exe (oder mit -ExecutableOnly direkt Chlaemmerli.exe).
    Linux:    Chlaemmerli-linux-x64.tar.gz mit der ausführbaren Datei Chlaemmerli und Chlaemmerli-x86_64.AppImage.
    macOS:    Chlaemmerli-osx-arm64.zip bzw. Chlaemmerli-osx-x64.zip mit Chlaemmerli.app (ad-hoc signiert, nicht notarisiert).
    Für Linux braucht es PowerShell 7, weil nur dort tar-Archive mit Ausführungsrechten entstehen.
    macOS-Pakete entstehen nur auf einem Mac: Er signiert die Programmdatei, ohne die sie auf Apple Silicon nicht startet.
.EXAMPLE
    .\Publish.ps1 -OutputDirectory .\dist -ExecutableOnly
.EXAMPLE
    pwsh .\Publish.ps1 -OutputDirectory .\dist -Runtime all
.EXAMPLE
    pwsh ./Publish.ps1 -OutputDirectory ./dist -Runtime macos
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    # Einzeln oder kommagetrennt (auch über -File): win-x64, linux-x64, osx-arm64, osx-x64,
    # all (Windows und Linux), macos (beide macOS-Pakete)
    [string[]]$Runtime = @('win-x64'),
    # Vorgabe für den Team-Ordner in den Einstellungen (Windows). Ohne sie ist der Team-Ordner anfangs leer.
    [string]$TeamDirectory,
    # Öffentlicher Schlüssel (Base64), mit dem die App Updates aus dem Team-Ordner prüft. Ohne ihn kommen Updates von GitHub.
    [ValidatePattern('^[A-Za-z0-9+/]*={0,2}$')][string]$UpdatePublicKey,
    [switch]$ExecutableOnly
)

$ErrorActionPreference = 'Stop'
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$project = Join-Path $PSScriptRoot 'src\Chlaemmerli\Chlaemmerli.csproj'
$knownRuntimes = @('win-x64', 'linux-x64', 'osx-arm64', 'osx-x64')
$Runtime = @($Runtime | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ } | ForEach-Object {
    switch ($_) { 'all' { 'win-x64', 'linux-x64' } 'macos' { 'osx-arm64', 'osx-x64' } default { $_ } }
} | Select-Object -Unique)
foreach ($rid in $Runtime) {
    if ($rid -notin $knownRuntimes) { throw "Unbekannte Runtime: $rid. Erlaubt sind $($knownRuntimes -join ', '), all und macos." }
    if ($rid.StartsWith('osx-') -and -not $IsMacOS) { throw "Das Paket für $rid lässt sich nur auf einem Mac bauen." }
}
[void][IO.Directory]::CreateDirectory($destination)

function Remove-Stage([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Container)) { return }
    $resolved = (Resolve-Path -LiteralPath $Path).Path
    # Resolve-Path, weil das Temp-Verzeichnis unter macOS ein Link ist (/var → /private/var).
    $tempParent = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path.TrimEnd([IO.Path]::DirectorySeparatorChar)
    if ([IO.Path]::GetDirectoryName($resolved) -eq $tempParent -and
        [IO.Path]::GetFileName($resolved) -match '^chlaemmerli-publish-[a-f0-9]{32}$' -and
        -not ((Get-Item -LiteralPath $resolved).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}

# tar.gz mit Unix-Rechten. TarWriter gibt es erst ab .NET 7, also nur in PowerShell 7.
function New-TarGz([string]$SourceDirectory, [string]$Archive, [string[]]$Executables) {
    if ($PSVersionTable.PSVersion.Major -lt 7) {
        throw 'Für das Linux-Paket braucht es PowerShell 7 (pwsh).'
    }
    $file = [IO.File]::Create($Archive)
    try {
        $gzip = [IO.Compression.GZipStream]::new($file, [IO.Compression.CompressionLevel]::Optimal)
        $writer = [System.Formats.Tar.TarWriter]::new($gzip, [System.Formats.Tar.TarEntryFormat]::Pax, $false)
        try {
            $root = (Resolve-Path -LiteralPath $SourceDirectory).Path.TrimEnd('\', '/')
            foreach ($item in Get-ChildItem -LiteralPath $root -Recurse -Force | Sort-Object FullName) {
                $name = $item.FullName.Substring($root.Length + 1).Replace('\', '/')
                if ($item.PSIsContainer) {
                    $entry = [System.Formats.Tar.PaxTarEntry]::new([System.Formats.Tar.TarEntryType]::Directory, $name + '/')
                    $entry.Mode = [IO.UnixFileMode]'UserRead, UserWrite, UserExecute, GroupRead, GroupExecute, OtherRead, OtherExecute'
                    $writer.WriteEntry($entry)
                    continue
                }
                $entry = [System.Formats.Tar.PaxTarEntry]::new([System.Formats.Tar.TarEntryType]::RegularFile, $name)
                $entry.Mode = if ($Executables -contains $name) {
                    [IO.UnixFileMode]'UserRead, UserWrite, UserExecute, GroupRead, GroupExecute, OtherRead, OtherExecute'
                } else {
                    [IO.UnixFileMode]'UserRead, UserWrite, GroupRead, OtherRead'
                }
                $entry.ModificationTime = $item.LastWriteTimeUtc
                $content = [IO.File]::OpenRead($item.FullName)
                try {
                    $entry.DataStream = $content
                    $writer.WriteEntry($entry)
                } finally {
                    $content.Dispose()
                }
            }
        } finally {
            $writer.Dispose()
            $gzip.Dispose()
        }
    } finally {
        $file.Dispose()
    }
}

# AppImage (Typ 2) für linux-x64: AppDir zusammenstellen, dann mit build\AppImageBuilder Laufzeit + SquashFS schreiben.
# Die Laufzeit liegt geprüft im Repo (build\appimage\README.md).
function New-AppImage([string]$Executable, [string]$Stage) {
    $runtime = Join-Path $PSScriptRoot 'build\appimage\runtime-x86_64'
    $expectedHash = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'build\appimage\runtime-x86_64.sha256') -Raw).Trim().Split(' ')[0]
    if ((Get-FileHash -LiteralPath $runtime -Algorithm SHA256).Hash -ne $expectedHash) {
        throw "Die AppImage-Laufzeit hat eine unerwartete Prüfsumme: $runtime"
    }

    $appDir = Join-Path $Stage 'Chlaemmerli.AppDir'
    [void][IO.Directory]::CreateDirectory((Join-Path $appDir 'usr\bin'))
    Copy-Item -LiteralPath $Executable -Destination (Join-Path $appDir 'usr\bin\Chlaemmerli')
    $icon = Join-Path $PSScriptRoot 'src\Chlaemmerli\Assets\Chlaemmerli.png'
    Copy-Item -LiteralPath $icon -Destination (Join-Path $appDir 'chlaemmerli.png')
    Copy-Item -LiteralPath $icon -Destination (Join-Path $appDir '.DirIcon')
    $utf8 = [Text.UTF8Encoding]::new($false)
    [IO.File]::WriteAllText((Join-Path $appDir 'AppRun'), (@(
        '#!/bin/sh',
        'HERE="$(dirname "$(readlink -f "$0")")"',
        'exec "$HERE/usr/bin/Chlaemmerli" "$@"',
        '') -join "`n"), $utf8)
    [IO.File]::WriteAllText((Join-Path $appDir 'chlaemmerli.desktop'), (@(
        '[Desktop Entry]',
        'Type=Application',
        'Name=Chlämmerli',
        'Comment=Tipps, Witze und Sprüche rund um Software-Entwicklung',
        'Exec=Chlaemmerli',
        'Icon=chlaemmerli',
        'Categories=Development;',
        'Terminal=false',
        '') -join "`n"), $utf8)

    $target = Join-Path $destination 'Chlaemmerli-x86_64.AppImage'
    $builder = Join-Path $PSScriptRoot 'build\AppImageBuilder\AppImageBuilder.csproj'
    & dotnet run --project $builder --configuration Release --disable-build-servers -- $appDir $runtime $target 'AppRun' 'usr/bin/Chlaemmerli' | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Das AppImage konnte nicht gebaut werden (Exitcode $LASTEXITCODE)." }
    $target
}

# Chlaemmerli.app für macOS: Programmdatei, Info.plist und Symbol, ad-hoc signiert und mit ditto gepackt (behält Rechte
# und Signatur). Ohne Apple-Zertifikat fragt Gatekeeper beim ersten Start nach, siehe .github/release-notes.md.
function New-MacApp([string]$Executable, [string]$Stage, [string]$Rid) {
    $app = Join-Path $Stage 'Chlaemmerli.app'
    $contents = Join-Path $app 'Contents'
    [void][IO.Directory]::CreateDirectory((Join-Path $contents 'MacOS'))
    [void][IO.Directory]::CreateDirectory((Join-Path $contents 'Resources'))
    $binary = Join-Path $contents 'MacOS/Chlaemmerli'
    Copy-Item -LiteralPath $Executable -Destination $binary
    & chmod 755 $binary

    # Symbol: aus der PNG (256 px) mit sips und iconutil, beides gehört zu macOS.
    $iconset = Join-Path $Stage 'Chlaemmerli.iconset'
    [void][IO.Directory]::CreateDirectory($iconset)
    $png = Join-Path $PSScriptRoot 'src/Chlaemmerli/Assets/Chlaemmerli.png'
    foreach ($size in 16, 32, 128, 256) {
        & sips -z $size $size $png --out (Join-Path $iconset "icon_${size}x${size}.png") | Out-Null
        if ($size -le 128) {
            & sips -z ($size * 2) ($size * 2) $png --out (Join-Path $iconset "icon_${size}x${size}@2x.png") | Out-Null
        }
    }
    & iconutil -c icns $iconset -o (Join-Path $contents 'Resources/Chlaemmerli.icns')
    if ($LASTEXITCODE -ne 0) { throw "iconutil ist mit Code $LASTEXITCODE fehlgeschlagen." }

    $version = ([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    $utf8 = [Text.UTF8Encoding]::new($false)
    [IO.File]::WriteAllText((Join-Path $contents 'Info.plist'), (@(
        '<?xml version="1.0" encoding="UTF-8"?>',
        '<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">',
        '<plist version="1.0">',
        '<dict>',
        '  <key>CFBundleIdentifier</key><string>ch.chlaemmerli.app</string>',
        '  <key>CFBundleName</key><string>Chlämmerli</string>',
        '  <key>CFBundleDisplayName</key><string>Chlämmerli</string>',
        '  <key>CFBundleExecutable</key><string>Chlaemmerli</string>',
        '  <key>CFBundleIconFile</key><string>Chlaemmerli</string>',
        '  <key>CFBundlePackageType</key><string>APPL</string>',
        "  <key>CFBundleShortVersionString</key><string>$version</string>",
        "  <key>CFBundleVersion</key><string>$version</string>",
        '  <key>NSHighResolutionCapable</key><true/>',
        '  <!-- Nur in der Menüleiste, kein Symbol im Dock. -->',
        '  <key>LSUIElement</key><true/>',
        '</dict>',
        '</plist>',
        '') -join "`n"), $utf8)

    & codesign --force --deep --sign - $app
    if ($LASTEXITCODE -ne 0) { throw "codesign ist mit Code $LASTEXITCODE fehlgeschlagen." }
    $target = Join-Path $destination "Chlaemmerli-$Rid.zip"
    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target }
    & ditto -c -k --keepParent $app $target
    if ($LASTEXITCODE -ne 0) { throw "ditto ist mit Code $LASTEXITCODE fehlgeschlagen." }
    $target
}

foreach ($rid in $Runtime) {
    $stage = Join-Path ([IO.Path]::GetTempPath()) ('chlaemmerli-publish-' + [guid]::NewGuid().ToString('N'))
    try {
        $publish = Join-Path $stage 'publish'
        [void][IO.Directory]::CreateDirectory($publish)
        $publishArguments = @(
            'publish', $project, '--configuration', 'Release', '--runtime', $rid,
            '--disable-build-servers',
            '--self-contained', 'true', '--output', $publish, '-p:PublishSingleFile=true',
            '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:EnableCompressionInSingleFile=true',
            '-p:DebugType=embedded'
        )
        # Ohne abschliessenden Backslash, sonst maskiert er das Anführungszeichen beim Aufruf von dotnet.
        if ($TeamDirectory) { $publishArguments += "-p:DefaultTeamDirectory=$($TeamDirectory.Trim().TrimEnd('\', '/'))" }
        if ($UpdatePublicKey) { $publishArguments += "-p:UpdatePublicKey=$UpdatePublicKey" }
        & dotnet @publishArguments
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish für $rid ist mit Code $LASTEXITCODE fehlgeschlagen." }

        $windows = $rid.StartsWith('win-')
        $exeName = if ($windows) { 'Chlaemmerli.exe' } else { 'Chlaemmerli' }
        $files = @(Get-ChildItem -LiteralPath $publish -Recurse -File -Force | Where-Object Extension -ne '.pdb')
        if ($files.Count -ne 1 -or $files[0].Name -ne $exeName) {
            throw "Die Veröffentlichung für $rid muss genau eine Datei $exeName enthalten. Ausgabedateien: $($files.Name -join ', ')"
        }

        if ($windows) {
            if ($ExecutableOnly) {
                $target = Join-Path $destination 'Chlaemmerli.exe'
                Copy-Item -LiteralPath $files[0].FullName -Destination $target -Force
            } else {
                $target = Join-Path $destination "Chlaemmerli-$rid.zip"
                Compress-Archive -LiteralPath $files[0].FullName -DestinationPath $target -Force
            }
        } elseif ($rid.StartsWith('osx-')) {
            $target = New-MacApp $files[0].FullName $stage $rid
        } else {
            $package = Join-Path $stage 'package'
            [void][IO.Directory]::CreateDirectory($package)
            Copy-Item -LiteralPath $files[0].FullName -Destination (Join-Path $package 'Chlaemmerli')
            $target = Join-Path $destination "Chlaemmerli-$rid.tar.gz"
            New-TarGz $package $target @('Chlaemmerli')
            Get-Item -LiteralPath $target
            $target = New-AppImage $files[0].FullName $stage
        }
        Get-Item -LiteralPath $target
    } finally {
        Remove-Stage $stage
    }
}
