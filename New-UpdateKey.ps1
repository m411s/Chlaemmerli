#Requires -Version 7
<#
.SYNOPSIS
    Erzeugt einmalig den Schlüssel, mit dem Deploy.ps1 Updates für den Team-Ordner signiert.
.DESCRIPTION
    Die Datei gehört nicht ins Repo und nicht in den Team-Ordner. Ohne sie nehmen installierte Exemplare keine neue Version aus dem
    Team-Ordner mehr an: Bewahre eine Kopie und das Passwort sicher auf, etwa im Passwortmanager.
.EXAMPLE
    pwsh .\New-UpdateKey.ps1 -Path $HOME\chlaemmerli-update.key
#>
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Path)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'build/UpdateSigning.ps1')
$target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
if (Test-Path -LiteralPath $target) { throw "Die Datei gibt es schon und wird nicht überschrieben: $target" }
$passphrase = Read-Host 'Neues Passwort' -AsSecureString
if (-not $passphrase.Length) { throw 'Ein leeres Passwort ist nicht erlaubt.' }
$again = Read-Host 'Passwort wiederholen' -AsSecureString
if ((ConvertFrom-SecureString $passphrase -AsPlainText) -cne (ConvertFrom-SecureString $again -AsPlainText)) {
    throw 'Die Passwörter stimmen nicht überein.'
}
New-UpdateSigningKey -Path $target -Passphrase $passphrase
"Schlüssel erzeugt: $target"
'Für Deploy.ps1: -SigningKey angeben oder die Umgebungsvariable CHLAEMMERLI_SIGNING_KEY auf diesen Pfad setzen.'
