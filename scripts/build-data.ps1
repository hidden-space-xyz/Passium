#Requires -Version 7.0
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$sources = Join-Path $root 'artifacts' 'sources'
$generated = Join-Path $root 'artifacts' 'generated'
$modules = Join-Path $sources 'zxcvbn-ts' 'node_modules'
$dataDir = Join-Path $root 'src' 'Passium' 'Data'

& (Join-Path $PSScriptRoot 'fetch-sources.ps1') -Destination $sources

node (Join-Path $PSScriptRoot 'parity' 'export-data.mjs') $modules $generated
if ($LASTEXITCODE -ne 0) { throw 'export-data.mjs failed' }

dotnet build (Join-Path $root 'src' 'Passium.DataBuilder') -c Release
if ($LASTEXITCODE -ne 0) { throw 'DataBuilder build failed' }
$builder = Join-Path $root 'src' 'Passium.DataBuilder' 'bin' 'Release' 'net10.0' 'Passium.DataBuilder.dll'

dotnet $builder zxcvbn --lists (Join-Path $generated 'zxcvbn-ts-dictionaries.json') --graphs (Join-Path $generated 'zxcvbn-ts-graphs.json') --out (Join-Path $dataDir 'zxcvbn.bin')
if ($LASTEXITCODE -ne 0) { throw 'zxcvbn data build failed' }

dotnet $builder digests --zxcvbn (Join-Path $dataDir 'zxcvbn.bin') --out (Join-Path $root 'src' 'Passium' 'Internal' 'Data' 'EmbeddedResourceDigests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Digest generation failed' }

node (Join-Path $PSScriptRoot 'parity' 'generate-vectors.mjs') $modules (Join-Path $root 'tests' 'Passium.UnitTests' 'Vectors' 'zxcvbn-ts-4.3.0-vectors.json') 4000
if ($LASTEXITCODE -ne 0) { throw 'Vector generation failed' }
