#Requires -Version 7.0
[CmdletBinding()]
param(
    [int]$MarkovSamples = 2000000,
    [ulong]$MarkovSeed = 20261207,
    [double]$ZipfExponent = 0.8,
    [double]$MinContextWeight = 2
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$sources = Join-Path $root 'data' 'sources'
$generated = Join-Path $root 'data' 'generated'
$package = Join-Path $sources 'zxcvbn-npm-4.4.2' 'extracted' 'package'
$dataDir = Join-Path $root 'src' 'Passium' 'Data'

& (Join-Path $PSScriptRoot 'fetch-sources.ps1') -Destination $sources

node (Join-Path $PSScriptRoot 'parity' 'export-data.mjs') $package $generated
if ($LASTEXITCODE -ne 0) { throw 'export-data.mjs failed' }

dotnet build (Join-Path $PSScriptRoot 'Passium.DataBuilder') -c Release
if ($LASTEXITCODE -ne 0) { throw 'DataBuilder build failed' }
$builder = Join-Path $PSScriptRoot 'Passium.DataBuilder' 'bin' 'Release' 'net10.0' 'Passium.DataBuilder.dll'

dotnet $builder zxcvbn --lists (Join-Path $generated 'zxcvbn-frequency-lists.json') --graphs (Join-Path $generated 'zxcvbn-adjacency-graphs.json') --out (Join-Path $dataDir 'zxcvbn.bin')
if ($LASTEXITCODE -ne 0) { throw 'zxcvbn data build failed' }

dotnet $builder markov --corpus (Join-Path $sources 'seclists' 'Pwdb_top-1000000.txt') --corpus (Join-Path $sources 'seclists' 'xato-net-10-million-passwords-1000000.txt') --out (Join-Path $dataDir 'markov.bin') --report (Join-Path $root 'docs' 'markov-model-report.md') --samples $MarkovSamples --seed $MarkovSeed --zipf $ZipfExponent --min-context-weight $MinContextWeight
if ($LASTEXITCODE -ne 0) { throw 'Markov model build failed' }

dotnet $builder digests --zxcvbn (Join-Path $dataDir 'zxcvbn.bin') --markov (Join-Path $dataDir 'markov.bin') --out (Join-Path $root 'src' 'Passium' 'Internal' 'Data' 'EmbeddedResourceDigests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Digest generation failed' }

node (Join-Path $PSScriptRoot 'parity' 'generate-vectors.mjs') $package (Join-Path $root 'tests' 'Passium.Tests' 'Vectors' 'zxcvbn-4.4.2-vectors.json') 4000
if ($LASTEXITCODE -ne 0) { throw 'Vector generation failed' }
