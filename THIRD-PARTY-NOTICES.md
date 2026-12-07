# Third-party notices

Passium is licensed under the GNU General Public License v3.0 (see `LICENSE`). It contains a port of an algorithm
and data from the projects listed below, which remain available under their own MIT licenses; their notices must
accompany every copy of Passium.

## zxcvbn

Passium's pattern-matching estimator is a C# port of zxcvbn 4.4.2, and the embedded resource
`src/Passium/Data/zxcvbn.bin` contains its frequency lists (derived by the zxcvbn authors from Wikipedia, the US
Census, television and film scripts and leaked password lists) and keyboard adjacency graphs.

Source: https://github.com/dropbox/zxcvbn (tag v4.4.2, commit f0735425180b130d6c57efbc044a47c0c8f1fd65) and the npm
package `zxcvbn@4.4.2`.

```
Copyright (c) 2012-2016 Dan Wheeler and Dropbox, Inc.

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
