#Requires -Version 7
# Signatur für Updates aus dem Team-Ordner. Deploy.ps1 und New-UpdateKey.ps1 laden diese Datei mit «. build\UpdateSigning.ps1».
# Das Format liest src\Chlaemmerli\Settings\UpdateManifest.cs.

function New-UpdateSigningKey {
    param([Parameter(Mandatory)][string]$Path, [securestring]$Passphrase)

    $key = [Security.Cryptography.ECDsa]::Create([Security.Cryptography.ECCurve]::CreateFromFriendlyName('nistP256'))
    try {
        if ($Passphrase) {
            $parameters = [Security.Cryptography.PbeParameters]::new([Security.Cryptography.PbeEncryptionAlgorithm]::Aes256Cbc,
                [Security.Cryptography.HashAlgorithmName]::SHA256, 600000)
            $pem = $key.ExportEncryptedPkcs8PrivateKeyPem([string](ConvertFrom-SecureString $Passphrase -AsPlainText), $parameters)
        } else {
            $pem = $key.ExportPkcs8PrivateKeyPem()
        }
        $options = [IO.FileStreamOptions]::new()
        $options.Mode = [IO.FileMode]::CreateNew # Einen vorhandenen Schlüssel nie überschreiben.
        $options.Access = [IO.FileAccess]::Write
        if (-not $IsWindows) { $options.UnixCreateMode = [IO.UnixFileMode]'UserRead, UserWrite' }
        $writer = [IO.StreamWriter]::new($Path, [Text.ASCIIEncoding]::new(), $options)
        try { $writer.WriteLine($pem) } finally { $writer.Dispose() }
    } finally {
        $key.Dispose()
    }
}

function Import-UpdateSigningKey {
    param([Parameter(Mandatory)][string]$Path, [securestring]$Passphrase)

    $pem = [IO.File]::ReadAllText($Path)
    $key = [Security.Cryptography.ECDsa]::Create()
    try {
        if ($pem.Contains('BEGIN ENCRYPTED PRIVATE KEY')) {
            if (-not $Passphrase) { $Passphrase = Read-Host 'Passwort des Signaturschlüssels' -AsSecureString }
            $key.ImportFromEncryptedPem($pem, [string](ConvertFrom-SecureString $Passphrase -AsPlainText))
        } else {
            $key.ImportFromPem($pem)
        }
        if ($key.KeySize -ne 256) { throw "Der Schlüssel muss ECDSA P-256 sein: $Path" }
        $key
    } catch {
        $key.Dispose()
        throw
    }
}

function Get-UpdatePublicKey {
    param([Parameter(Mandatory)][Security.Cryptography.ECDsa]$Key)

    [Convert]::ToBase64String($Key.ExportSubjectPublicKeyInfo())
}

# Schreibt UPDATE.txt (Kopfzeile, Version, dann Zeilen wie in SHA256SUMS.txt) und UPDATE.sig.
function Write-UpdateManifest {
    param(
        [Parameter(Mandatory)][Security.Cryptography.ECDsa]$Key,
        [Parameter(Mandatory)][string]$Directory,
        [Parameter(Mandatory)][string]$Version,
        [Parameter(Mandatory)][string[]]$HashLines
    )

    $text = (@('chlaemmerli-update-1', "version $Version") + $HashLines -join "`n") + "`n"
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes($text)
    $signature = $Key.SignData($bytes, [Security.Cryptography.HashAlgorithmName]::SHA256)
    [IO.File]::WriteAllBytes((Join-Path $Directory 'UPDATE.txt'), $bytes)
    [IO.File]::WriteAllText((Join-Path $Directory 'UPDATE.sig'), [Convert]::ToBase64String($signature))
}
