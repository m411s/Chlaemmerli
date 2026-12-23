#Requires -Version 7
<#
.SYNOPSIS
    Baut Chlämmerli aus einem Quell-Snapshot und veröffentlicht es versioniert auf der Dateifreigabe.
.DESCRIPTION
    <Destination>\<Version>\  Chlaemmerli.exe, Chlaemmerli-linux-x64.tar.gz, Chlaemmerli-x86_64.AppImage, Chlaemmerli-source-<Version>.zip, SHA256SUMS.txt,
                              UPDATE.txt und UPDATE.sig (signierte Liste, ohne die Chlämmerli die Version nicht anbietet)
    <Destination>\latest\     Chlaemmerli.lnk mit der EXE des Versionsordners als Ziel
    <Destination>\README.md   Anleitung für Benutzer aus docs\share-README.md
    PowerShell 7 ist nötig, weil das Linux-Paket ein tar-Archiv mit Ausführungsrechten ist.
#>
[CmdletBinding()]
param(
    # Team-Ordner auf der Dateifreigabe. Ohne Angabe gilt die Umgebungsvariable CHLAEMMERLI_TEAM_DIRECTORY.
    # Die App bekommt ihn als Vorgabe für den Team-Ordner mit.
    [string]$Destination = $env:CHLAEMMERLI_TEAM_DIRECTORY,
    [string]$ExpectedVersion,
    # Privater Schlüssel aus New-UpdateKey.ps1. Ohne Angabe gilt die Umgebungsvariable CHLAEMMERLI_SIGNING_KEY.
    [string]$SigningKey = $env:CHLAEMMERLI_SIGNING_KEY,
    # Nur Chlaemmerli.exe für Windows, ohne Linux-Pakete.
    [switch]$WindowsOnly
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($Destination)) {
    throw 'Kein Ziel angegeben. -Destination <Team-Ordner> übergeben oder die Umgebungsvariable CHLAEMMERLI_TEAM_DIRECTORY setzen.'
}
if ([string]::IsNullOrWhiteSpace($SigningKey)) {
    throw 'Kein Signaturschlüssel angegeben. -SigningKey <Datei> übergeben oder die Umgebungsvariable CHLAEMMERLI_SIGNING_KEY setzen. New-UpdateKey.ps1 erzeugt einen.'
}
. (Join-Path $PSScriptRoot 'build/UpdateSigning.ps1')
$unixRuntimes = @('linux-x64')

function Get-PlainDeploymentDirectory {
    param([string]$Path, [string]$Parent)

    if (-not (Test-Path -LiteralPath $Path)) { return }
    $item = Get-Item -LiteralPath $Path -Force
    if (-not $item.PSIsContainer -or $item.FullName -ne $Path -or
        $item.Parent.FullName.TrimEnd('\') -ne $Parent.TrimEnd('\') -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Der Ordner darf nicht ersetzt werden: $Path"
    }
    $item
}

function Clear-StagingDirectory {
    param([string]$Path, [string]$Parent)

    $directory = Get-PlainDeploymentDirectory $Path $Parent
    if (-not $directory) { return }
    for ($attempt = 0; $attempt -lt 4; $attempt++) {
        try {
            [IO.Directory]::Delete($directory.FullName, $true)
            return
        } catch {
            if (-not [IO.Directory]::Exists($directory.FullName)) { return }
            if ($attempt -eq 3) {
                Write-Warning "Staging-Ordner konnte nicht entfernt werden: $($directory.FullName). $($_.Exception.Message)"
            } else {
                Start-Sleep -Milliseconds 400
            }
        }
    }
}

function Move-PreviousRelease {
    param([string]$Path, [string]$Backup, [string[]]$ExpectedFiles)

    $directory = Get-PlainDeploymentDirectory $Path $destinationRoot.FullName
    if (-not $directory) { return }
    $extra = @(Get-ChildItem -LiteralPath $directory.FullName -Force | Where-Object {
        $_.PSIsContainer -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $_.Name -notin $ExpectedFiles
    })
    if ($extra.Count) { throw "Der Ordner enthält zusätzliche Dateien und wurde nicht ersetzt: $Path" }
    try {
        [IO.Directory]::Move($directory.FullName, $Backup)
    } catch {
        throw "Der Ordner $Path lässt sich nicht ersetzen. Läuft Chlämmerli noch aus diesem Ordner? Beende es über das Tray-Symbol. $($_.Exception.Message)"
    }
}

function Copy-ReleaseSourceTree {
    param([string]$From, [string]$To)

    $sourceDirectory = Get-Item -LiteralPath $From -Force
    if (-not $sourceDirectory.PSIsContainer -or ($sourceDirectory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Unerwarteter Quellordner: $From"
    }
    [void][IO.Directory]::CreateDirectory($To)
    foreach ($entry in Get-ChildItem -LiteralPath $From -Force) {
        if ($entry.Name -in 'bin', 'obj', 'dist', 'TestResults', '.git', '.vs', '.idea' -or
            $entry.Name -match '^(?:\.env(?:\.|$))|(?:\.(?:user|suo|pfx|key)$)') { continue }
        if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Verknüpfter Quellpfad kann nicht gepackt werden: $($entry.FullName)"
        }
        $target = Join-Path $To $entry.Name
        if ($entry.PSIsContainer) { Copy-ReleaseSourceTree $entry.FullName $target }
        else { Copy-Item -LiteralPath $entry.FullName -Destination $target }
    }
}

function New-ReleaseSource {
    param([string]$Snapshot, [string]$Archive)

    [void][IO.Directory]::CreateDirectory($Snapshot)
    foreach ($name in 'README.md', 'global.json', 'NuGet.Config', 'Publish.ps1', 'Deploy.ps1', 'New-UpdateKey.ps1', 'azure-pipelines.yml',
                      '.gitignore', '.gitattributes') {
        $file = Get-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Force
        if ($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Unerwartete Quelldatei: $($file.FullName)"
        }
        Copy-Item -LiteralPath $file.FullName -Destination $Snapshot
    }
    foreach ($name in 'src', 'tests', 'docs', 'build') {
        Copy-ReleaseSourceTree (Join-Path $PSScriptRoot $name) (Join-Path $Snapshot $name)
    }
    [IO.Compression.ZipFile]::CreateFromDirectory($Snapshot, $Archive, [IO.Compression.CompressionLevel]::Optimal, $false)
}

# Die Anleitung im Wurzelordner gehört zu keiner Version. Klappt das Kopieren nicht, bleibt die neue Version trotzdem stehen.
function Publish-ShareReadme {
    param([string]$Source, [string]$Root)

    $target = Join-Path $Root 'README.md'
    $temp = "$target.tmp-$deploymentId"
    try {
        $existing = Get-Item -LiteralPath $target -Force -ErrorAction SilentlyContinue
        if ($existing -and ($existing.PSIsContainer -or ($existing.Attributes -band [IO.FileAttributes]::ReparsePoint))) {
            throw "$target ist keine normale Datei."
        }
        Copy-Item -LiteralPath $Source -Destination $temp
        Move-Item -LiteralPath $temp -Destination $target -Force
        $target
    } catch {
        Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue
        Write-Warning "README.md auf dem Ziel wurde nicht aktualisiert: $($_.Exception.Message)"
    }
}

function Invoke-Publish {
    param([string]$Snapshot, [string]$Output, [string[]]$Runtimes, [switch]$ExecutableOnly)

    # Eigener Prozess, damit er beendet ist, bevor der Snapshot-Ordner gelöscht wird.
    $publishArguments = @('-NoProfile', '-NonInteractive', '-File', (Join-Path $Snapshot 'Publish.ps1'),
        '-OutputDirectory', $Output, '-Runtime', ($Runtimes -join ','), '-TeamDirectory', $destinationPath,
        '-UpdatePublicKey', $updatePublicKey)
    if ($ExecutableOnly) { $publishArguments += '-ExecutableOnly' }
    & (Get-Process -Id $PID).Path @publishArguments | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Veröffentlichung fehlgeschlagen (Exitcode $LASTEXITCODE)." }
}

$destinationPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
$signingKeyPath = (Resolve-Path -LiteralPath $SigningKey).ProviderPath
if ([IO.Path]::GetFullPath($signingKeyPath).StartsWith([IO.Path]::GetFullPath($destinationPath).TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw "Der Signaturschlüssel darf nicht im Team-Ordner liegen: $signingKeyPath"
}
$destinationRoot = [IO.Directory]::CreateDirectory($destinationPath)
if ($destinationRoot.Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw "Das Veröffentlichungsziel muss ein normaler Ordner sein: $destinationPath"
}

$deploymentId = [guid]::NewGuid().ToString('N')
$tempRoot = (Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName
$localStage = Join-Path $tempRoot "Chlaemmerli-Deploy-$deploymentId"
$remoteStage = Join-Path $destinationRoot.FullName ".deploy-$deploymentId"
$lockPath = Join-Path $destinationRoot.FullName '.deploy.lock'
$deploymentLock = [IO.FileStream]::new($lockPath, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite,
    [IO.FileShare]::None, 4096, [IO.FileOptions]::DeleteOnClose)
$keepRemoteStage = $false
$updateKey = $null

try {
    $updateKey = Import-UpdateSigningKey $signingKeyPath
    $updatePublicKey = Get-UpdatePublicKey $updateKey
    $snapshot = Join-Path $localStage 'source'
    $archive = Join-Path $localStage 'Chlaemmerli-source.zip'
    [void][IO.Directory]::CreateDirectory($localStage)
    New-ReleaseSource $snapshot $archive

    $publishedFiles = Join-Path $localStage 'app'
    Invoke-Publish $snapshot $publishedFiles @('win-x64') -ExecutableOnly
    if (-not $WindowsOnly) { Invoke-Publish $snapshot $publishedFiles $unixRuntimes }

    $exe = Get-Item -LiteralPath (Join-Path $publishedFiles 'Chlaemmerli.exe')
    $version = ($exe.VersionInfo.ProductVersion -split '\+', 2)[0]
    if ($version -notmatch '^\d+\.\d+\.\d+(?:\.\d+)?(?:-[a-zA-Z0-9]+(?:[.-][a-zA-Z0-9]+)*)?$') {
        throw "Ungültige Produktversion: $version"
    }
    if ($ExpectedVersion -and $version -ne $ExpectedVersion) {
        throw "Die gebaute Version ist $version. Erwartet wurde $ExpectedVersion."
    }

    $archiveName = "Chlaemmerli-source-$version.zip"
    $manifestName = 'SHA256SUMS.txt'
    $packageNames = @($unixRuntimes | ForEach-Object { "Chlaemmerli-$_.tar.gz" }) + @('Chlaemmerli-x86_64.AppImage')
    $versionStage = Join-Path $remoteStage 'version'
    $latestStage = Join-Path $remoteStage 'latest'
    [void][IO.Directory]::CreateDirectory($versionStage)
    [void][IO.Directory]::CreateDirectory($latestStage)

    $sources = [ordered]@{ 'Chlaemmerli.exe' = $exe.FullName }
    if (-not $WindowsOnly) {
        foreach ($name in $packageNames) { $sources[$name] = Join-Path $publishedFiles $name }
    }
    $sources[$archiveName] = $archive
    $artifactHashes = [ordered]@{}
    foreach ($name in $sources.Keys) {
        $artifactHashes[$name] = (Get-FileHash -LiteralPath $sources[$name] -Algorithm SHA256).Hash
        Copy-Item -LiteralPath $sources[$name] -Destination (Join-Path $versionStage $name)
        if ((Get-FileHash -LiteralPath (Join-Path $versionStage $name) -Algorithm SHA256).Hash -ne $artifactHashes[$name]) {
            throw "Die Kopie auf dem Ziel hat eine abweichende Prüfsumme: $name"
        }
    }
    $manifest = @($artifactHashes.GetEnumerator() | ForEach-Object { "$($_.Value.ToLowerInvariant()) *$($_.Key)" })
    [IO.File]::WriteAllLines((Join-Path $versionStage $manifestName), [string[]]$manifest, [Text.ASCIIEncoding]::new())
    Write-UpdateManifest -Key $updateKey -Directory $versionStage -Version $version -HashLines $manifest

    $versionPath = Join-Path $destinationRoot.FullName $version
    $latestPath = Join-Path $destinationRoot.FullName 'latest'
    $versionExe = Join-Path $versionPath $exe.Name
    $shortcutName = 'Chlaemmerli.lnk'
    $shortcutPath = Join-Path $latestStage $shortcutName
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $versionExe
    $shortcut.WorkingDirectory = $versionPath
    $shortcut.IconLocation = "$versionExe,0"
    $shortcut.Description = "Chlämmerli $version"
    $shortcut.Save()

    $savedShortcut = $shell.CreateShortcut($shortcutPath)
    if (-not (Test-Path -LiteralPath $shortcutPath -PathType Leaf) -or $savedShortcut.TargetPath -ne $versionExe -or
        ($savedShortcut.IconLocation -replace ',\s*0$', '').Trim('"') -ne $versionExe) {
        throw 'Die Verknüpfung zur veröffentlichten EXE konnte nicht erstellt werden.'
    }

    $previousVersion = Join-Path $remoteStage 'previous-version'
    $previousLatest = Join-Path $remoteStage 'previous-latest'
    $versionInstalled = $false
    $latestInstalled = $false
    try {
        Move-PreviousRelease $versionPath $previousVersion (@($exe.Name, $archiveName, $manifestName, 'UPDATE.txt', 'UPDATE.sig') + $packageNames)
        [IO.Directory]::Move($versionStage, $versionPath)
        $versionInstalled = $true
        Move-PreviousRelease $latestPath $previousLatest @($shortcutName)
        [IO.Directory]::Move($latestStage, $latestPath)
        $latestInstalled = $true
    } catch {
        try {
            if ($latestInstalled) { [IO.Directory]::Move($latestPath, $latestStage) }
            if ([IO.Directory]::Exists($previousLatest)) { [IO.Directory]::Move($previousLatest, $latestPath) }
            if ($versionInstalled) { [IO.Directory]::Move($versionPath, $versionStage) }
            if ([IO.Directory]::Exists($previousVersion)) { [IO.Directory]::Move($previousVersion, $versionPath) }
        } catch {
            $keepRemoteStage = $true
            throw "Die vorige Veröffentlichung konnte nicht vollständig wiederhergestellt werden. Sichere Daten liegen in $remoteStage. $($_.Exception.Message)"
        }
        throw
    }

    $readme = Publish-ShareReadme (Join-Path $snapshot 'docs\share-README.md') $destinationRoot.FullName

    [pscustomobject]@{
        Version = $version
        Versionsordner = $versionPath
        Latest = $latestPath
        Readme = $readme
        Pakete = @($artifactHashes.Keys) -join ', '
        Checksums = Join-Path $versionPath $manifestName
    }
} finally {
    if ($updateKey) { $updateKey.Dispose() }
    try {
        try {
            if (-not $keepRemoteStage) { Clear-StagingDirectory $remoteStage $destinationRoot.FullName }
        } finally {
            Clear-StagingDirectory $localStage $tempRoot
        }
    } finally {
        $deploymentLock.Dispose()
    }
}
