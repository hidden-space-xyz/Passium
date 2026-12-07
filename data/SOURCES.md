# Data sources

Every input to the embedded data is pinned to an immutable version and verified by SHA-256 before use.
`tools/fetch-sources.ps1` downloads and verifies them; `tools/build-data.ps1` rebuilds every generated artifact.
Downloaded sources are not versioned (`data/sources/` is ignored); the scripts fetch them again on demand.

| File                                                 | Source                                                                                                                                                                 | SHA-256                                                            | License |
| ---------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------ | ------- |
| `zxcvbn-npm-4.4.2/zxcvbn-4.4.2.tgz`                  | https://registry.npmjs.org/zxcvbn/-/zxcvbn-4.4.2.tgz (npm integrity `sha512-Bq0B+ixT/DMyG8kgX2xWcI5jUvCwqrMxSFam7m0lAf78nf04hv6lNCsyLYdyYTrCVMqNDY/206K7eExYCeSyUQ==`) | `0b3ebb60ec2df2340e1b8b70e4cb2657a3ceb192781d299310e7aceaa606cd22` | MIT     |
| `seclists/Pwdb_top-1000000.txt`                      | danielmiessler/SecLists @ `d5812f847177eb614638b39093a7c7a47e4fd4fe`                                                                                                   | `e9a88f67aafe65496682dc374559ee714e978bee50314767494c3e37a18c9fc8` | MIT     |
| `seclists/xato-net-10-million-passwords-1000000.txt` | danielmiessler/SecLists @ `d5812f847177eb614638b39093a7c7a47e4fd4fe`                                                                                                   | `424a3e03a17df0a2bc2b3ca749d81b04e79d59cb7aeec8876a5a3f308d0caf51` | MIT     |
| `seclists/LICENSE`                                   | danielmiessler/SecLists @ `d5812f847177eb614638b39093a7c7a47e4fd4fe`                                                                                                   | `3dbdc93d5f8829de0941744841730a09c106d0732e5ae0e98ca1d77be7ded66c` | MIT     |

The frequency lists and adjacency graphs in the npm package's `src/*.coffee` files were verified byte-identical to
the GitHub tag v4.4.2 (commit `f0735425180b130d6c57efbc044a47c0c8f1fd65`). The data is taken from the npm package's
compiled `lib/` modules, so the parity vectors and the embedded data come from exactly the code that is tested.

## Generated artifacts

| Artifact                                                | Produced by                                                                                         | SHA-256                                                            |
| ------------------------------------------------------- | --------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------ |
| `src/Passium/Data/zxcvbn.bin`                           | `Passium.DataBuilder zxcvbn`                                                                        | `f443f2f21b963d6c0e99860031b9d6eb822d8acda952531c7ab1858cfc2491c9` |
| `src/Passium/Data/markov.bin`                           | `Passium.DataBuilder markov` (2,000,000 samples, seed 20261207, Zipf 0.8, minimum context weight 2) | `ec6e94517e6fccee7a66a72ca4111ffe358e69c283081765e563eb3e4e00c316` |
| `src/Passium/Internal/Data/EmbeddedResourceDigests.cs`  | `Passium.DataBuilder digests`                                                                       | compiled copy of the two digests above                             |
| `tests/Passium.Tests/Vectors/zxcvbn-4.4.2-vectors.json` | `tools/parity/generate-vectors.mjs` (4,000 generated plus curated vectors, seed 5920030)            | depends on the reference year                                      |
