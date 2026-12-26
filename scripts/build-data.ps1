#Requires -Version 7.0
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$sources = Join-Path $root 'artifacts' 'sources'
$modules = Join-Path $sources 'zxcvbn-ts' 'node_modules'
$library = Join-Path $root 'src' 'Passium'

& (Join-Path $PSScriptRoot 'fetch-sources.ps1') -Destination $sources

node (Join-Path $PSScriptRoot 'parity' 'build-data.mjs') $modules (Join-Path $library 'Data' 'zxcvbn.bin') (Join-Path $library 'Internal' 'Data' 'EmbeddedResourceDigests.cs')
if ($LASTEXITCODE -ne 0) { throw 'zxcvbn data build failed' }

node (Join-Path $PSScriptRoot 'parity' 'generate-vectors.mjs') $modules (Join-Path $root 'tests' 'Passium.UnitTests' 'Vectors' 'zxcvbn-ts-4.3.0-vectors.json') 4000
if ($LASTEXITCODE -ne 0) { throw 'Vector generation failed' }
