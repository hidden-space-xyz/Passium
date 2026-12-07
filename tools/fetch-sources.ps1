#Requires -Version 7.0
[CmdletBinding()]
param(
    [string]$Destination = (Join-Path $PSScriptRoot '..' 'data' 'sources')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$sources = @(
    @{ Path = 'zxcvbn-npm-4.4.2/zxcvbn-4.4.2.tgz'; Url = 'https://registry.npmjs.org/zxcvbn/-/zxcvbn-4.4.2.tgz'; Sha256 = '0b3ebb60ec2df2340e1b8b70e4cb2657a3ceb192781d299310e7aceaa606cd22' },
    @{ Path = 'seclists/Pwdb_top-1000000.txt'; Url = 'https://raw.githubusercontent.com/danielmiessler/SecLists/d5812f847177eb614638b39093a7c7a47e4fd4fe/Passwords/Common-Credentials/Pwdb_top-1000000.txt'; Sha256 = 'e9a88f67aafe65496682dc374559ee714e978bee50314767494c3e37a18c9fc8' },
    @{ Path = 'seclists/xato-net-10-million-passwords-1000000.txt'; Url = 'https://raw.githubusercontent.com/danielmiessler/SecLists/d5812f847177eb614638b39093a7c7a47e4fd4fe/Passwords/Common-Credentials/xato-net-10-million-passwords-1000000.txt'; Sha256 = '424a3e03a17df0a2bc2b3ca749d81b04e79d59cb7aeec8876a5a3f308d0caf51' },
    @{ Path = 'seclists/LICENSE'; Url = 'https://raw.githubusercontent.com/danielmiessler/SecLists/d5812f847177eb614638b39093a7c7a47e4fd4fe/LICENSE'; Sha256 = '3dbdc93d5f8829de0941744841730a09c106d0732e5ae0e98ca1d77be7ded66c' }
)

foreach ($source in $sources) {
    $target = Join-Path $Destination $source.Path
    New-Item -ItemType Directory -Force -Path (Split-Path $target -Parent) | Out-Null
    if (-not (Test-Path $target) -or (Get-FileHash -Algorithm SHA256 $target).Hash -ne $source.Sha256.ToUpperInvariant()) {
        Write-Host "Downloading $($source.Url)"
        Invoke-WebRequest -Uri $source.Url -OutFile $target -UseBasicParsing
    }

    $actual = (Get-FileHash -Algorithm SHA256 $target).Hash
    if ($actual -ne $source.Sha256.ToUpperInvariant()) {
        Remove-Item -Force $target
        throw "SHA-256 mismatch for $($source.Path): expected $($source.Sha256), got $actual"
    }

    Write-Host "Verified $($source.Path)"
}

$extracted = Join-Path $Destination 'zxcvbn-npm-4.4.2' 'extracted'
if (-not (Test-Path (Join-Path $extracted 'package' 'lib' 'main.js'))) {
    New-Item -ItemType Directory -Force -Path $extracted | Out-Null
    tar -xzf (Join-Path $Destination 'zxcvbn-npm-4.4.2' 'zxcvbn-4.4.2.tgz') -C $extracted
}
