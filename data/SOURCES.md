# Data sources

Every input to the embedded data is pinned to an immutable version and verified by SHA-256 before use.
`tools/fetch-sources.ps1` downloads and verifies them and extracts the npm packages into
`data/sources/zxcvbn-ts/node_modules`; `tools/build-data.ps1` rebuilds every generated artifact. Downloaded sources
are not versioned (`data/sources/` is ignored); the scripts fetch them again on demand.

## zxcvbn-ts

The dictionaries and keyboard graphs come from the zxcvbn-ts language packages, and the parity vectors from
`@zxcvbn-ts/core`. Every package below was published from the same zxcvbn-ts commit,
`f85444e5abd102b197bd2959880766de8dbaab3e`. Each tarball's npm integrity (SHA-512) was checked against the registry
before its SHA-256 was pinned. `@zxcvbn-ts/dictionary-compression` decompresses the language packages' word lists,
and `fastest-levenshtein` is a dependency of `@zxcvbn-ts/core`. Neither is embedded.

| File | Package | SHA-256 | License |
| ---- | ------- | ------- | ------- |
| `npm/core-4.3.0.tgz` | `@zxcvbn-ts/core@4.3.0` (npm integrity `sha512-Y5Nes+T9TweCdA/X1zji6KZiepThNP52kNXAo9omdyI5fltlDqIBgFeIwEepehzVUiGdYvL+YsbCYyyS3yn2nw==`) | `866a284af257294e9fc292690a694d614b8d8c5f7743f24ac87c42ab58f205b1` | MIT |
| `npm/dictionary-compression-3.0.1.tgz` | `@zxcvbn-ts/dictionary-compression@3.0.1` (npm integrity `sha512-p3KyPzxGc3vWSap5hHA6SllbUCmh7s+NtpGyC3qEWrxYJT9t9TUAzjPm48Okipo+UUyPQfDlIvTcs9JRShBFiQ==`) | `855b1ea58401918178c4d66d274438ce4ec84dc491e5e054c53892ddeb2d87f6` | MIT |
| `npm/language-common-4.2.0.tgz` | `@zxcvbn-ts/language-common@4.2.0` (npm integrity `sha512-LPcIu73i+ZV2fYPRDAd/JfaBblFUMVXSjupxkr0NU04wViVkYuzZ6ncw6pDgUdm7MMM5llMMzkbzhKrwXgv1tg==`) | `0a29da6a37b208a20f18dfb15531faea75496d6c8df06d25a384a7ef707bab77` | MIT |
| `npm/language-ar-4.2.1.tgz` | `@zxcvbn-ts/language-ar@4.2.1` (npm integrity `sha512-nfUrSGsv+9tu5sslJTki/+lsAaEAK7IQiM/5SAdwxG8bDw/z8xKe+3tVN3K9Ploup+dKyimwgrhMstwYr8GpRw==`) | `d2d5fa12b79128eeaeca8ab69d8dd223577c27c366a68b28c1e0f5a693b71951` | MIT |
| `npm/language-cs-4.1.2.tgz` | `@zxcvbn-ts/language-cs@4.1.2` (npm integrity `sha512-sVJACU/8nMsuzneZuNB9KvZmHKafb+iOos6cn34sh21DQjEDlbJjU8O7Hx1lnAdfneUEXyi8kJQjdqdQUx6tIQ==`) | `cae6c851f344e39793de95454f8d8e4696c4ff9c12f2234953b8cd6f0bba5106` | MIT |
| `npm/language-da-dk-4.1.2.tgz` | `@zxcvbn-ts/language-da-dk@4.1.2` (npm integrity `sha512-e6tVd939rSgayPG29nHnN14YqgPJm19z+z7mDOdK+9ustA5jJAaxuIKcS2NZ62jcz9zZk4XH8aIY8C93NlzG/g==`) | `1efb8d443ecb50e216c666d2906b97c4eb33d9ad27d2559f8c99ee0dc192ef5b` | MIT |
| `npm/language-de-4.1.2.tgz` | `@zxcvbn-ts/language-de@4.1.2` (npm integrity `sha512-nSCUtdGk9Il3wxfE80dTHFJc6GXgiC/69j4MNB9KCuDeSSxkmC4USk44Z9Ndh19hLIL2Di8sb6jg6LMlLbw0Iw==`) | `b7b9ab7032637c5638e1d5bf23f3769ffdbe604e13675174fc0ee4973b49de00` | MIT |
| `npm/language-en-4.1.2.tgz` | `@zxcvbn-ts/language-en@4.1.2` (npm integrity `sha512-VICTXVOYrfSCtmrLLv41x4nx34H+BEJO2FPYMUXK3DGYxVtBfqUKx9Xq9WfxBpDAvvlQ4DocUA9bqNN18zKMXA==`) | `70cfefe7197ec97b988ebf388cfe7853c6f93636f1da51297498b741955fcf67` | MIT |
| `npm/language-es-es-4.1.3.tgz` | `@zxcvbn-ts/language-es-es@4.1.3` (npm integrity `sha512-i0J5lJ4cn9GeqPWhn0n0DHUVjeI31AKQEm/692qb8DQ37r/7ZxH350xZh4bVaETaxQQZCTyDUnKMf+FTqPQE4w==`) | `6ec1efa91723ff77fdb7dc5c67654c8a211790dcbfcdedd73b1abf243175d8aa` | MIT |
| `npm/language-fa-4.2.1.tgz` | `@zxcvbn-ts/language-fa@4.2.1` (npm integrity `sha512-7++eu62gO2zBOAb3cVkiMtFZiFDjyVv39u+Wsx7z/hDfotiRXF981Z8AUtcTA/N4p6TkGjnwa7j5z5eicF2skA==`) | `a8f4837808e336aa8b48c227d3484975c70755a0e8d9c4e408501654924c87ae` | MIT |
| `npm/language-fi-4.1.2.tgz` | `@zxcvbn-ts/language-fi@4.1.2` (npm integrity `sha512-Qaa16TfO1ttOUfG/Nit+ufwX8a37q+9fZT4VzHo7O4bDHWFBp3oLGngEkPlmoXg7L8QNVzvpNL3YCs/3E47n+w==`) | `77d1acfaabbffaf699b485efadb23a1820b3220c3b43e9918b5bb1b31a31bd41` | MIT |
| `npm/language-fr-4.1.3.tgz` | `@zxcvbn-ts/language-fr@4.1.3` (npm integrity `sha512-AaIa0o8Ae1t0g5aYFeEY2rcQCi4uFDLBc+3EihfWEjUpw8JpNxsS4aFrTvbbuB93AWtusP1EivJ6kFFgwwd3tQ==`) | `46a345561d472ab4cad98172504a65517c8e7af4b04863c159c23d1de0b4ac87` | MIT |
| `npm/language-hr-4.1.2.tgz` | `@zxcvbn-ts/language-hr@4.1.2` (npm integrity `sha512-0Hfs04xTmzg5evjxisiCp64yhs+VzE09FKr9sR52GxnEXSEy7R5YYrM7lUl+fzBiuM2a2JmNZ0nOFyBEOyCkMw==`) | `c98c7442b845803ee6763ec3b4870fa9c12819db7653d525074379a756549c01` | MIT |
| `npm/language-id-4.1.2.tgz` | `@zxcvbn-ts/language-id@4.1.2` (npm integrity `sha512-unecSSca20yBSOYvkLWuu6HWPw0TnGQAbXUQYtRjkBoLZPNp/f9CWmAKqL9319rkl6eauotk6zBN1yNJQ5nbTA==`) | `419c9f72c5134adcf93840f9c96a6bc0a8b28c6a5c7ff38c66b6b1f2a4540c2a` | MIT |
| `npm/language-it-4.1.2.tgz` | `@zxcvbn-ts/language-it@4.1.2` (npm integrity `sha512-DdzSnqC1n4siER16Z/Ir8IbIaMeikhOvd37qefxVGahxIROl5X859DieT1607FFRmrAUxc7IG2EYUi877zSgsg==`) | `9496ee6a1a6481463ce7a18bf9a1337c4e1e2c0293e568c3de11746628d364d5` | MIT |
| `npm/language-ja-4.1.2.tgz` | `@zxcvbn-ts/language-ja@4.1.2` (npm integrity `sha512-2QIzSyisXFcYv5LGsRWHKuQ/x9/PByKnTf8WF2x+tzz1wT/gyhUwhMWDLri6VzxnKgLdMUc9fld15ls2guEFyw==`) | `f79656be305ca5a3d4c3916283b2d192ce3cef87b4c017e9afe0e6dfb7a0dfc5` | MIT |
| `npm/language-ko-4.3.1.tgz` | `@zxcvbn-ts/language-ko@4.3.1` (npm integrity `sha512-KHUPz3iYk/7TQ6isVUBfAch16wCSDhafPZLPxoArs8uON++BU99R/PY3AAR9rFoz4DXlbxul/xtgm6vHsQxHVA==`) | `dc3e2ba73232ec19fa66c40a49b6b8e32f1845f0d8478b818064df4e66f1ac5b` | MIT |
| `npm/language-ku-4.1.2.tgz` | `@zxcvbn-ts/language-ku@4.1.2` (npm integrity `sha512-he4k63dyNeVLK+ZfbUW47Cn04o6NBBIKHA95e0fonWHPaZ1FporJHMXpkkE2ne02s72I+xWpArSmA6isboZtsA==`) | `32803b6ad721299046aaee5ac239abf4fb1908ea6664e138d8732429a7bda1f6` | MIT |
| `npm/language-nl-be-4.1.2.tgz` | `@zxcvbn-ts/language-nl-be@4.1.2` (npm integrity `sha512-9FIE9E7ecb9yLj9dRRuj9JesheSfVskI03CEZU/154gPDufi3NQqAv19c6baCXzO6tLlBHjihsqUoEhsHmsZdg==`) | `dba53795cd9ebbdecb43cb147d6e86efd18ce11470bc4836707c458278fb3720` | MIT |
| `npm/language-pl-4.1.2.tgz` | `@zxcvbn-ts/language-pl@4.1.2` (npm integrity `sha512-D4j/3eFGGIZhoPsaj3rFHU+libTAvmnFJmBuMTYy1BM3gKl+iwh24ulwoUE+vdLiV8Xw7iDi3OyNTYyzJfMviw==`) | `51157741f7a512670e0bc390310776bf8cffd4c57e0e579e1d155070bc7452ec` | MIT |
| `npm/language-pt-br-4.1.2.tgz` | `@zxcvbn-ts/language-pt-br@4.1.2` (npm integrity `sha512-iLC3cGBaxCmODZeI5ZCoLp6wrzdpz1PlFIok+X0eAAM9XfdyCZEPb1rnnKB0eV1jk76R+e1/A9Y/u9E4JKjh9g==`) | `9922ac0ea3d4089de52fb495468fa8e35fb9f2765094a8446e4ad408df6d805f` | MIT |
| `npm/language-ro-4.1.3.tgz` | `@zxcvbn-ts/language-ro@4.1.3` (npm integrity `sha512-h4WdV4MDCTLpqdIaGcTBx4Xuxj2BkoCcpFMSZYRI6fPYUT5MmZCsmEplmmfxnLM6hqpI4/bNyPWjIWnj1X9fgw==`) | `8f7ade0bff22c174f8624b9a687a6610d5eee5dbbbac5ee7fdca73a6a52659a0` | MIT |
| `npm/language-ru-4.1.1.tgz` | `@zxcvbn-ts/language-ru@4.1.1` (npm integrity `sha512-259eLm20eoDkP0hE5xy429V9vqZLyLeDlrHnSoxzJ9tLyZrgMpU28kSXtXFt8NI394dZJBaQbDwp8PHUhjGAaw==`) | `1dbec16ca73373ae8909c20276c21381ee1df99a921d1df90969f9254cf4bd85` | MIT |
| `npm/language-th-4.2.1.tgz` | `@zxcvbn-ts/language-th@4.2.1` (npm integrity `sha512-isNjqxjwmaWH5rfowvImadmPPOocCx5c5h7NaSFAq6XE4TBx0cJpbbKPxdiHoBnJH/azTXLdZjOOvilGGnqJ2Q==`) | `dca6d95184cea3557f9500e1edeaee9adc38a74b4fe22f37266a3b4f8530c022` | MIT |
| `npm/language-tr-4.1.2.tgz` | `@zxcvbn-ts/language-tr@4.1.2` (npm integrity `sha512-AlHrh9lGuDv7OS9aYv9mgqnY034v674WnEVLf0BCIolRGgPQP70g7IR8lKDXm5epBGgs4iILCIhfRX1kD+QBJQ==`) | `a662cfc2208676aafae45079ca8558b73dcc363cefd1a4e2186946e2cbe9eb82` | MIT |
| `npm/language-zh-4.1.2.tgz` | `@zxcvbn-ts/language-zh@4.1.2` (npm integrity `sha512-NWS0q8oSxWeA/5tygqxQB6e6hxsNSzpvdDLb7/Umci4M25twj4f3ukyNTHLsb8XroevjaJvix5L6oZZR+byP6g==`) | `682fe01b533303a68722b63d372e9347f012ee910f324b76852b0bd5435a7a32` | MIT |
| `npm/fastest-levenshtein-1.0.16.tgz` | `fastest-levenshtein@1.0.16` (npm integrity `sha512-eRnCtTTtGZFpQCwhJiUOuxPQWRXVKYDn0b2PeHfXL6/Zi53SLAzAHfVhVWK2AryC/WH05kGfxhFIPvTF0SXQzg==`) | `650310ac51ee96ae0f900751d47b2846f038b80fd3380f35533605f3704c5b5f` | MIT |

The language packages derive their word lists from third-party sources (OpenSubtitles 2024 frequency lists via OPUS,
Wikipedia, national statistics offices, the EFF diceware list, Mark Burnett's password corpus and others), each
listed with its terms in the package's `NOTICE.md` and `THIRD_PARTY_LICENSES.md` and summarised in
`THIRD-PARTY-NOTICES.md`.

## Markov model corpus

| File | Source | SHA-256 | License |
| ---- | ------ | ------- | ------- |
| `seclists/Pwdb_top-1000000.txt` | danielmiessler/SecLists @ `d5812f847177eb614638b39093a7c7a47e4fd4fe` | `e9a88f67aafe65496682dc374559ee714e978bee50314767494c3e37a18c9fc8` | MIT |
| `seclists/xato-net-10-million-passwords-1000000.txt` | danielmiessler/SecLists @ `d5812f847177eb614638b39093a7c7a47e4fd4fe` | `424a3e03a17df0a2bc2b3ca749d81b04e79d59cb7aeec8876a5a3f308d0caf51` | MIT |
| `seclists/LICENSE` | danielmiessler/SecLists @ `d5812f847177eb614638b39093a7c7a47e4fd4fe` | `3dbdc93d5f8829de0941744841730a09c106d0732e5ae0e98ca1d77be7ded66c` | MIT |

## Generated artifacts

| Artifact | Produced by | SHA-256 |
| -------- | ----------- | ------- |
| `src/Passium/Data/zxcvbn.bin` | `Passium.DataBuilder zxcvbn` (388 dictionaries of the 24 language packages, 7 keyboard graphs) | `9287e40fb0b2c42ac27fdedb5031a3a1e63e226348603ef9950a7a43e0d1db99` |
| `src/Passium/Data/markov.bin` | `Passium.DataBuilder markov` (2,000,000 samples, seed 20261207, Zipf 0.8, minimum context weight 2) | `ec6e94517e6fccee7a66a72ca4111ffe358e69c283081765e563eb3e4e00c316` |
| `src/Passium/Internal/Data/EmbeddedResourceDigests.cs` | `Passium.DataBuilder digests` | compiled copy of the two digests above |
| `tests/Passium.Tests/Vectors/zxcvbn-ts-4.3.0-vectors.json` | `tools/parity/generate-vectors.mjs` (4,000 generated plus curated and adversarial vectors, seed 20261207) | depends on the reference year |
