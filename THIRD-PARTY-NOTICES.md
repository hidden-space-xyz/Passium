# Third-party notices

Passium is licensed under the GNU General Public License v3.0 (see `LICENSE`). It contains a port of an algorithm
and data from the projects listed below, which remain available under their own licenses; their notices must
accompany every copy of Passium.

## zxcvbn-ts

Passium's pattern-matching estimator is a C# port of `@zxcvbn-ts/core` 4.3.0, which descends from Dropbox's zxcvbn,
and the embedded resource `src/Passium/Data/zxcvbn.bin` contains the dictionaries and keyboard adjacency graphs of
the 24 zxcvbn-ts language packages listed in `data/SOURCES.md`.

Source: https://github.com/zxcvbn-ts/zxcvbn (commit f85444e5abd102b197bd2959880766de8dbaab3e) and the npm packages
`@zxcvbn-ts/core@4.3.0` and `@zxcvbn-ts/language-*`.

```
Copyright (c) 2012-2016 Dan Wheeler and Dropbox, Inc.
Copyright (c) 2021 @zxcvbn-ts

Permission is hereby granted, free of charge, to any person obtaining
a copy of this software and associated documentation files (the
"Software"), to deal in the Software without restriction, including
without limitation the rights to use, copy, modify, merge, publish,
distribute, sublicense, and/or sell copies of the Software, and to
permit persons to whom the Software is furnished to do so, subject to
the following conditions:

The above copyright notice and this permission notice shall be
included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

### Data in the zxcvbn-ts language packages

The zxcvbn-ts authors built the word lists from the sources below and publish them under the MIT license. The
attributions they require are reproduced here.

**Common words (OpenSubtitles 2024 via OPUS).** The `commonWords-*` dictionaries of every language package are
derived from the OpenSubtitles 2024 frequency lists provided by Helsinki-NLP / OPUS (https://opus.nlpl.eu/), licensed
under the Open Data Commons Attribution License (ODC-BY) 1.0 (https://opendatacommons.org/licenses/by/1-0/). Original
data is attributed to subtitle contributors and rights holders (https://www.opensubtitles.org/). The packages contain
a processed derivative: tokenized text, frequency aggregation, normalization and filtering. This product is not
endorsed by the dataset providers. Citation: P. Lison and J. Tiedemann, 2016, *OpenSubtitles2016: Extracting Large
Parallel Corpora from Movie and TV Subtitles*, Proceedings of LREC 2016.

**Wikipedia words.** The `wikipedia-*` dictionaries are token frequency lists extracted by zxcvbn-ts from the
Wikipedia article dumps of each language (https://dumps.wikimedia.org/).

**Common passwords and diceware (`@zxcvbn-ts/language-common`).**

```
passwords.json
Source: Mark Burnett's ten million passwords release
(https://medium.com/xato-security/today-i-am-releasing-ten-million-passwords-b6278bbe7495)
As in the original zxcvbn (https://github.com/dropbox/zxcvbn#acknowledgments):
Mark Burnett for releasing his 10M password corpus and for his 2005 book, Perfect Passwords: Selection, Protection, Authentication.
License: the source author states that he is releasing the data set to the public domain
(see the source article above). No position is taken here on the legal effect of that
dedication in every jurisdiction.

diceware.json
Source: Electronic Frontier Foundation, "New Wordlists for Random Passphrases" (2016)
(https://www.eff.org/deeplinks/2016/07/new-wordlists-random-passphrases)
Obtained via https://github.com/dmuth/diceware/blob/main/assets/wordlist/wordlist-5-dice-eff.js
(Apache-2.0 repository; the wordlist there is credited to the EFF page above).
License: no licence is stated for the wordlist itself. The EFF website states that its original
material is licensed under Creative Commons Attribution 4.0 International (CC BY 4.0)
(https://www.eff.org/copyright).
```

**Names.** The first and last name dictionaries come from the sources recorded in zxcvbn-ts's
`data-scripts/lists.ts`: the Spanish National Statistics Institute (INE), the French INSEE, Statbel (Belgium), the
Finnish Digital and Population Data Services Agency (DVV), dane.gov.pl (Poland), IBGE (Brazil), Portuguese
Wiktionary, prijmeni.cz (Czech Republic), FakerJS locale data (Croatian, Korean, Russian, Thai and Turkish) and
public name lists on GitHub (`dominictarr/random-name`, `arineng/arincli`, `n0kovo/danish-wordlists`, `hrueger`,
`bgwastu` and `allanlewis` gists, `daniesy/romanian`, `limzykenneth/chinese-wordlist`, `Greenwolf/Spray`,
`tomoyukikashiro/zxcvbn-japanese-data`, `AKhateeb/arabic-names`, `winkcor/persian-first-names` and
`farbodbj/iranian-surname-frequencies`). The FakerJS license:

```
Faker - Copyright (c) 2022-2025

This software consists of voluntary contributions made by many individuals.
For exact contribution history, see the revision history
available at https://github.com/faker-js/faker

Permission is hereby granted, free of charge, to any person obtaining
a copy of this software and associated documentation files (the
"Software"), to deal in the Software without restriction, including
without limitation the rights to use, copy, modify, merge, publish,
distribute, sublicense, and/or sell copies of the Software, and to
permit persons to whom the Software is furnished to do so, subject to
the following conditions:

The above copyright notice and this permission notice shall be
included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

===

From: https://github.com/faker-js/faker/commit/a9f98046c7d5eeaabe12fc587024c06d683800b8
To: https://github.com/faker-js/faker/commit/29234378807c4141588861f69421bf20b5ac635e

Based on faker.js, copyright Marak Squires and contributor, what follows below is the original license.

===

faker.js - Copyright (c) 2011-2020
Marak Squires
http://github.com/marak/faker.js/

faker.js was inspired by and has used data definitions from:

 * https://github.com/stympy/faker/ - Copyright (c) 2007-2010 Benjamin Curtis
 * http://search.cpan.org/~jasonk/Data-Faker-0.07/ - Copyright 2004-2005 by Jason Kohles

Permission is hereby granted, free of charge, to any person obtaining
a copy of this software and associated documentation files (the
"Software"), to deal in the Software without restriction, including
without limitation the rights to use, copy, modify, merge, publish,
distribute, sublicense, and/or sell copies of the Software, and to
permit persons to whom the Software is furnished to do so, subject to
the following conditions:

The above copyright notice and this permission notice shall be
included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

**Word sequences and keyboard graphs.** The number, weekday, month, season, color, direction, size, military
alphabet, planet and zodiac lists and the `azerty`, `dvorak`, `jcuken`, `keypad`, `keypadMac`, `qwerty` and `qwertz`
adjacency graphs were written by the zxcvbn-ts authors.

## SecLists

The embedded Markov model `src/Passium/Data/markov.bin` contains character n-gram statistics computed from
`Passwords/Common-Credentials/Pwdb_top-1000000.txt` and
`Passwords/Common-Credentials/xato-net-10-million-passwords-1000000.txt`. The passwords themselves are not
distributed.

Source: https://github.com/danielmiessler/SecLists (commit d5812f847177eb614638b39093a7c7a47e4fd4fe).

```
MIT License

Copyright (c) 2018 Daniel Miessler

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
