#Requires -Version 7.0
[CmdletBinding()]
param(
    [string]$Destination = (Join-Path $PSScriptRoot '..' 'data' 'sources')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$npmPackages = @(
    @{ Package = '@zxcvbn-ts/core'; Version = '4.3.0'; Sha256 = '866a284af257294e9fc292690a694d614b8d8c5f7743f24ac87c42ab58f205b1' },
    @{ Package = '@zxcvbn-ts/dictionary-compression'; Version = '3.0.1'; Sha256 = '855b1ea58401918178c4d66d274438ce4ec84dc491e5e054c53892ddeb2d87f6' },
    @{ Package = '@zxcvbn-ts/language-common'; Version = '4.2.0'; Sha256 = '0a29da6a37b208a20f18dfb15531faea75496d6c8df06d25a384a7ef707bab77' },
    @{ Package = '@zxcvbn-ts/language-ar'; Version = '4.2.1'; Sha256 = 'd2d5fa12b79128eeaeca8ab69d8dd223577c27c366a68b28c1e0f5a693b71951' },
    @{ Package = '@zxcvbn-ts/language-cs'; Version = '4.1.2'; Sha256 = 'cae6c851f344e39793de95454f8d8e4696c4ff9c12f2234953b8cd6f0bba5106' },
    @{ Package = '@zxcvbn-ts/language-da-dk'; Version = '4.1.2'; Sha256 = '1efb8d443ecb50e216c666d2906b97c4eb33d9ad27d2559f8c99ee0dc192ef5b' },
    @{ Package = '@zxcvbn-ts/language-de'; Version = '4.1.2'; Sha256 = 'b7b9ab7032637c5638e1d5bf23f3769ffdbe604e13675174fc0ee4973b49de00' },
    @{ Package = '@zxcvbn-ts/language-en'; Version = '4.1.2'; Sha256 = '70cfefe7197ec97b988ebf388cfe7853c6f93636f1da51297498b741955fcf67' },
    @{ Package = '@zxcvbn-ts/language-es-es'; Version = '4.1.3'; Sha256 = '6ec1efa91723ff77fdb7dc5c67654c8a211790dcbfcdedd73b1abf243175d8aa' },
    @{ Package = '@zxcvbn-ts/language-fa'; Version = '4.2.1'; Sha256 = 'a8f4837808e336aa8b48c227d3484975c70755a0e8d9c4e408501654924c87ae' },
    @{ Package = '@zxcvbn-ts/language-fi'; Version = '4.1.2'; Sha256 = '77d1acfaabbffaf699b485efadb23a1820b3220c3b43e9918b5bb1b31a31bd41' },
    @{ Package = '@zxcvbn-ts/language-fr'; Version = '4.1.3'; Sha256 = '46a345561d472ab4cad98172504a65517c8e7af4b04863c159c23d1de0b4ac87' },
    @{ Package = '@zxcvbn-ts/language-hr'; Version = '4.1.2'; Sha256 = 'c98c7442b845803ee6763ec3b4870fa9c12819db7653d525074379a756549c01' },
    @{ Package = '@zxcvbn-ts/language-id'; Version = '4.1.2'; Sha256 = '419c9f72c5134adcf93840f9c96a6bc0a8b28c6a5c7ff38c66b6b1f2a4540c2a' },
    @{ Package = '@zxcvbn-ts/language-it'; Version = '4.1.2'; Sha256 = '9496ee6a1a6481463ce7a18bf9a1337c4e1e2c0293e568c3de11746628d364d5' },
    @{ Package = '@zxcvbn-ts/language-ja'; Version = '4.1.2'; Sha256 = 'f79656be305ca5a3d4c3916283b2d192ce3cef87b4c017e9afe0e6dfb7a0dfc5' },
    @{ Package = '@zxcvbn-ts/language-ko'; Version = '4.3.1'; Sha256 = 'dc3e2ba73232ec19fa66c40a49b6b8e32f1845f0d8478b818064df4e66f1ac5b' },
    @{ Package = '@zxcvbn-ts/language-ku'; Version = '4.1.2'; Sha256 = '32803b6ad721299046aaee5ac239abf4fb1908ea6664e138d8732429a7bda1f6' },
    @{ Package = '@zxcvbn-ts/language-nl-be'; Version = '4.1.2'; Sha256 = 'dba53795cd9ebbdecb43cb147d6e86efd18ce11470bc4836707c458278fb3720' },
    @{ Package = '@zxcvbn-ts/language-pl'; Version = '4.1.2'; Sha256 = '51157741f7a512670e0bc390310776bf8cffd4c57e0e579e1d155070bc7452ec' },
    @{ Package = '@zxcvbn-ts/language-pt-br'; Version = '4.1.2'; Sha256 = '9922ac0ea3d4089de52fb495468fa8e35fb9f2765094a8446e4ad408df6d805f' },
    @{ Package = '@zxcvbn-ts/language-ro'; Version = '4.1.3'; Sha256 = '8f7ade0bff22c174f8624b9a687a6610d5eee5dbbbac5ee7fdca73a6a52659a0' },
    @{ Package = '@zxcvbn-ts/language-ru'; Version = '4.1.1'; Sha256 = '1dbec16ca73373ae8909c20276c21381ee1df99a921d1df90969f9254cf4bd85' },
    @{ Package = '@zxcvbn-ts/language-th'; Version = '4.2.1'; Sha256 = 'dca6d95184cea3557f9500e1edeaee9adc38a74b4fe22f37266a3b4f8530c022' },
    @{ Package = '@zxcvbn-ts/language-tr'; Version = '4.1.2'; Sha256 = 'a662cfc2208676aafae45079ca8558b73dcc363cefd1a4e2186946e2cbe9eb82' },
    @{ Package = '@zxcvbn-ts/language-zh'; Version = '4.1.2'; Sha256 = '682fe01b533303a68722b63d372e9347f012ee910f324b76852b0bd5435a7a32' },
    @{ Package = 'fastest-levenshtein'; Version = '1.0.16'; Sha256 = '650310ac51ee96ae0f900751d47b2846f038b80fd3380f35533605f3704c5b5f' }
)

$sources = [System.Collections.Generic.List[hashtable]]::new()
foreach ($npm in $npmPackages) {
    $file = ($npm.Package -replace '^@[^/]+/', '') + "-$($npm.Version).tgz"
    $sources.Add(@{
            Path    = "npm/$file"
            Url     = "https://registry.npmjs.org/$($npm.Package)/-/$file"
            Sha256  = $npm.Sha256
            Package = $npm.Package
        })
}

$sources.Add(@{ Path = 'seclists/Pwdb_top-1000000.txt'; Url = 'https://raw.githubusercontent.com/danielmiessler/SecLists/d5812f847177eb614638b39093a7c7a47e4fd4fe/Passwords/Common-Credentials/Pwdb_top-1000000.txt'; Sha256 = 'e9a88f67aafe65496682dc374559ee714e978bee50314767494c3e37a18c9fc8' })
$sources.Add(@{ Path = 'seclists/xato-net-10-million-passwords-1000000.txt'; Url = 'https://raw.githubusercontent.com/danielmiessler/SecLists/d5812f847177eb614638b39093a7c7a47e4fd4fe/Passwords/Common-Credentials/xato-net-10-million-passwords-1000000.txt'; Sha256 = '424a3e03a17df0a2bc2b3ca749d81b04e79d59cb7aeec8876a5a3f308d0caf51' })
$sources.Add(@{ Path = 'seclists/LICENSE'; Url = 'https://raw.githubusercontent.com/danielmiessler/SecLists/d5812f847177eb614638b39093a7c7a47e4fd4fe/LICENSE'; Sha256 = '3dbdc93d5f8829de0941744841730a09c106d0732e5ae0e98ca1d77be7ded66c' })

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

$modules = Join-Path $Destination 'zxcvbn-ts' 'node_modules'
if (Test-Path $modules) {
    Remove-Item -Recurse -Force $modules
}

foreach ($source in $sources) {
    if (-not $source.ContainsKey('Package')) {
        continue
    }

    $packageDir = Join-Path $modules ($source.Package -split '/')
    New-Item -ItemType Directory -Force -Path $packageDir | Out-Null
    tar -xzf (Join-Path $Destination $source.Path) -C $packageDir --strip-components=1
    if ($LASTEXITCODE -ne 0) { throw "Could not extract $($source.Path)" }
}

Write-Host "Extracted $(@($sources | Where-Object { $_.ContainsKey('Package') }).Count) npm packages to $modules"
