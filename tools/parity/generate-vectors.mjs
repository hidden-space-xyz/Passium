import { writeFileSync } from 'node:fs';
import { existingPath, outputFile } from './repository-paths.mjs';
import { loadZxcvbnTs, MAX_LENGTH, MAX_USER_INPUTS } from './zxcvbn-ts.mjs';

const [, , modulesArg, outArg, countArg, seedArg] = process.argv;
if (!modulesArg || !outArg) {
  console.error('usage: node generate-vectors.mjs <zxcvbn-ts-node-modules-dir> <out-file> [generated-count] [seed]');
  process.exit(2);
}

const modulesDir = existingPath(modulesArg, 'zxcvbn-ts-node-modules-dir');
const outFile = outputFile(outArg, 'out-file');
const { core, dictionary, graphs, versions } = loadZxcvbnTs(modulesDir);
const referenceYear = new Date().getFullYear();
const zxcvbn = new core.ZxcvbnFactory({ dictionary, graphs, maxLength: MAX_LENGTH });
const { l33tTable } = zxcvbn.options;
const generatedCount = Number.parseInt(countArg ?? '4000', 10);
const seed = Number.parseInt(seedArg ?? '20261207', 10);
const ch = (...codes) => String.fromCodePoint(...codes);

function mulberry32(initial) {
  let a = initial >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const random = mulberry32(seed);
const int = (min, max) => min + Math.floor(random() * (max - min + 1));
const pick = (items) => items[int(0, items.length - 1)];
const chance = (p) => random() < p;

const dictionaryNames = Object.keys(dictionary).filter((name) => dictionary[name].length > 0);
const sequenceNames = dictionaryNames.filter((name) => /^(cardinalNumbers|ordinalNumbers|daysOfWeek|months|seasons|timePeriods|rainbowColors|directions|intermediateDirections|sizeProgression|militaryAlphabet|planets|zodiacSigns|chineseZodiac)-/.test(name));

function word() {
  const list = dictionary[pick(dictionaryNames)];
  const limit = chance(0.6) ? Math.min(list.length, 2000) : list.length;
  return String(list[int(0, limit - 1)]);
}

function capitalize(w) {
  switch (int(0, 5)) {
    case 0: return w.toUpperCase();
    case 1: return w.charAt(0).toUpperCase() + w.slice(1);
    case 2: return w.slice(0, -1) + w.charAt(w.length - 1).toUpperCase();
    case 3: return w.split('').map((c) => (chance(0.4) ? c.toUpperCase() : c)).join('');
    default: return w;
  }
}

const l33tify = (w) => w.split('').map((c) => (l33tTable[c] && chance(0.6) ? pick(l33tTable[c]) : c)).join('');
const reverse = (w) => Array.from(w).reverse().join('');

function dictionaryToken() {
  let w = word();
  if (chance(0.35)) w = capitalize(w);
  if (chance(0.3)) w = l33tify(w);
  if (chance(0.12)) w = reverse(w);
  return w;
}

function wordSequenceToken() {
  const list = dictionary[pick(sequenceNames)];
  const count = int(2, Math.min(4, list.length));
  const start = int(0, list.length - count);
  const separator = pick(['', '', ' ', '-', '_', '.', '..', '-_', 'camel']);
  const words = list.slice(start, start + count).map(String);
  if (chance(0.15)) words.reverse();
  if (separator === 'camel') {
    return words.map((w, k) => (k === 0 ? w : w.charAt(0).toUpperCase() + w.slice(1))).join('');
  }
  return words.join(separator);
}

function separatedToken() {
  const separator = pick([' ', ',', ';', ':', '|', '/', '\\', '_', '.', '-']);
  const parts = Array.from({ length: int(2, 4) }, () => (chance(0.6) ? word() : digits()));
  return parts.join(chance(0.2) ? separator + separator : separator);
}

function digits() {
  let s = '';
  const n = int(1, 4);
  for (let k = 0; k < n; k++) s += String(int(0, 9));
  return s;
}

const year = () => String(int(1900, 2099));

function date() {
  const d = int(1, 31);
  const m = int(1, 12);
  const y = int(1940, 2099);
  const separator = pick(['', '', '/', '-', '.', '_', ' ', '\\']);
  const pad = (v) => (chance(0.5) ? String(v).padStart(2, '0') : String(v));
  const yy = chance(0.5) ? String(y) : String(y % 100).padStart(2, '0');
  const order = int(0, 2);
  const parts = order === 0 ? [pad(d), pad(m), yy] : order === 1 ? [pad(m), pad(d), yy] : [yy, pad(m), pad(d)];
  return parts.join(separator);
}

function keyboardWalk() {
  const graph = graphs[pick(Object.keys(graphs))];
  let current = pick(Object.keys(graph));
  let out = current;
  const length = int(3, 9);
  let direction = int(0, graph[current].length - 1);
  while (out.length < length) {
    const adjacent = graph[current];
    if (chance(0.3)) direction = int(0, adjacent.length - 1);
    let neighbor = adjacent[direction];
    for (let tries = 0; !neighbor && tries < 10; tries++) {
      direction = int(0, adjacent.length - 1);
      neighbor = adjacent[direction];
    }
    if (!neighbor) break;
    const next = neighbor.length > 1 && chance(0.2) ? neighbor[1] : neighbor[0];
    out += next;
    current = next;
    if (!graph[current]) break;
  }
  return out;
}

function repeatToken() {
  const base = chance(0.4) ? pick(['a', 'z', '1', '!', 'ab', 'abc', '123', 'xy', 'Ab1', ch(0x1f600), 'a' + ch(0x1f511)]) : dictionaryToken().slice(0, int(1, 4));
  return base.repeat(int(2, 4));
}

function sequenceToken() {
  const alphabet = Array.from(pick([
    'abcdefghijklmnopqrstuvwxyz', 'ABCDEFGHIJKLMNOPQRSTUVWXYZ', '0123456789',
    ch(...Array.from({ length: 24 }, (_, k) => 0x3b1 + k)), ch(...Array.from({ length: 32 }, (_, k) => 0x430 + k)),
    ch(...Array.from({ length: 31 }, (_, k) => 0xe0 + k)), ch(...Array.from({ length: 10 }, (_, k) => 0x1f600 + k)),
  ]));
  const step = pick([1, 1, 1, 2, 3]);
  const length = int(3, 8);
  const start = int(0, alphabet.length - 1);
  const ascending = chance(0.7);
  let s = '';
  for (let k = 0; k < length; k++) {
    const index = ascending ? start + k * step : start - k * step;
    if (index < 0 || index >= alphabet.length) break;
    s += alphabet[index];
  }
  return s.length > 0 ? s : 'abc';
}

function randomChars() {
  const pool = 'abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789!@#$%^&*()-_=+[]{};:\'",.<>/?\\|`~ ';
  let s = '';
  const n = int(1, 8);
  for (let k = 0; k < n; k++) s += pool[int(0, pool.length - 1)];
  return s;
}

const unicodePool = [
  0xe9, 0xf1, 0xfc, 0xe7, 0xdf, 0xf8, 0xc9, 0xd1, 0xdc, 0xbf, 0xa1, 0xd7, 0xf7, 0xff, 0x130, 0x131, 0x1e9e, 0x3a3, 0x3c2,
  0x3c3, 0x436, 0x44f, 0x416, 0x3bb, 0x3c0, 0x4e2d, 0x6587, 0x65e5, 0x672c, 0x20ac, 0xa3, 0x627, 0x644, 0xe01, 0x1c5, 0x1f88,
  0xfb00, 0x301, 0x307, 0x2028, 0x3000, 0x1f600, 0x1f511, 0x10400,
];

function unicodeChars() {
  let s = '';
  const n = int(1, 5);
  for (let k = 0; k < n; k++) {
    const code = pick(unicodePool);
    s += ch(code);
  }
  return s;
}

const generators = [
  [dictionaryToken, 40], [wordSequenceToken, 8], [separatedToken, 5], [digits, 8], [year, 5], [date, 8], [keyboardWalk, 10],
  [repeatToken, 6], [sequenceToken, 6], [randomChars, 8], [unicodeChars, 5],
];
const totalWeight = generators.reduce((sum, [, weight]) => sum + weight, 0);

function generator() {
  let r = random() * totalWeight;
  for (const [fn, weight] of generators) {
    if (r < weight) return fn;
    r -= weight;
  }
  return generators[0][0];
}

const joiners = ['', '', '', ' ', '.', '_', '-', '!', '@', '#', '1', '123'];

function generatePassword() {
  const tokens = int(1, 4);
  let s = '';
  for (let k = 0; k < tokens; k++) {
    if (k > 0) s += pick(joiners);
    s += generator()();
  }
  if (chance(0.05)) {
    const target = int(40, 110);
    while (s.length < target) s += generator()();
  }
  return s;
}

const curated = [
  '', 'a', 'A', '1', 'aa', 'zxcvbn', 'qwER43@!', 'Tr0ub4dour&3', 'correcthorsebatterystaple', 'coRrecth0rseba++ery9.23.2007staple$',
  'p@ssword', 'p@$$word', '123456', '123456789', '11111111', 'zxcvbnm,./', 'love88', 'angel08', 'monkey13', 'iloveyou',
  'woaini', 'wang', 'tianya', 'zhang198822', 'li4478', 'a6a4Aa8a', 'b6b4Bb8b', 'z6z4Zz8z', 'aiIl1|4', 'ryanhunter2000',
  'asdfghju7654rewq', 'AOEUIDHG&*()LS_', '12345678', 'defghi6789', 'rosebud', 'Rosebud', 'ROSEBUD', 'rosebuD', 'ros3bud99',
  'r0s3bud99', 'R0$38uD99', 'verlineVANDERMARK', 'eheuczkqyq', 'rWibMFACxAUGZmxhVncy', 'Ba9ZyWABu99[BK#6MBgbH88Tofv)vs$w',
  'password', 'Password1', 'P@ssw0rd', 'P@ssw0rd!', 'drowssap', 'DROWSSAP', 'qwerty', 'qwertyuiop', '1qaz2wsx', '1qaz2wsx3edc',
  'zaq12wsx', 'abc123', 'abcabcabc', 'aaaaaa', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa', '1234567890', '9876543210', 'abcdefghijklmnopqrstuvwxyz',
  'zyxwvu', 'acegikmoqsuwy', '13579', '97531', '1991', '2016', '1990', '2013', '2026', '2049', '2099', '01/01/1991', '13.05.2015',
  '2015_06_04', '111504', '1191', '11111', '11111991', '19911111', '1-1-91', '9 11 2001', '12\\25\\1999', 'neverforget13/3/1997',
  'thx1138', 'ScoRpi0ns', 'do you know', 'D0g..................', 'abcdabcdabcd', 'aabaab', 'aabaabaabaab', 'ab12ab12ab12',
  '789456123', '/*-+', '7412369', '159753', 'aoeuidhtns', ',.pyfgcrl', 'qwertzuiop', 'azertyuiop', '!@#$%^&*()', '~!@#$%^&*()_+',
  'QWERTYUIOP{}|', 'hjkl', 'jjjjjjjj', 'superman', 'batman', 'Batman123', 'b4tm4n', 'n4mt4b', 'maria', 'MARIA1985', 'garcia',
  'smith', 'Smith2020', 'johnsmith', 'desarrollador', 'Desarrollador2024!', 'desarr0ll4d0r', 'rodallorrased', 'contraseña',
  'contraseña123', 'mañana2024', 'murciélago', 'electrodoméstico', 'Ñandú99', 'passwort', 'Kennwort123', 'motdepasse', 'mot de passe',
  'parola', 'senha123', 'wachtwoord', 'hasło', 'salasana', 'adgangskode', 'şifre', 'parolă', 'lozinka', 'kata sandi', 'heslo',
  ch(0x43f, 0x430, 0x440, 0x43e, 0x43b, 0x44c), ch(0x43f, 0x430, 0x440, 0x43e, 0x43b, 0x44c) + '123', ch(0x5bc6, 0x7801) + '123456',
  ch(0x1f600, 0x1f600, 0x1f600, 0x1f600), ch(0x1f511, 0x1f511) + 'password', 'Ünïcödé', ch(0x130, 0x73, 0x74, 0x61, 0x6e, 0x62, 0x75, 0x6c),
  ch(0x3a3, 0x391, 0x3a3), 'abc\n123', 'abc\r\nabc\r\nabc', 'line line ', 'tab\ttab\ttab', '    ', 'a b c d e f',
  'the quick brown fox jumps', 'Th3Qu1ckBr0wnF0x', 'ilovemydog', 'ilovemydog2024!', 'iloveyou4ever', 'letmein', 'letmein!',
  'trustno1', 'TrustNo1!', 'constructor', 'Constructor1', 'toString', 'valueOf', 'hasownproperty', '__proto__', 'xkcd936',
  'Xk7#pQ9!mL2$vR', '4bR!9qZ@2wE#', 'Zt8$Lp3^Wq6&', 'Mb-41-Rz-92', 'qwe123qwe123', '1q2w3e4r5t', 'q1w2e3r4t5', 'aaaaaaaaaa1',
  'onetwothree', 'oneTwoThree', 'one-two-three', 'one_two_three', 'one.two.three', 'one two three', 'one..two..three',
  'onetwo  three', 'unodostres', 'lunes-martes-miercoles', 'mondaytuesday', 'januaryfebruarymarch', 'redorangeyellow',
  'northsoutheastwest', 'alphabravocharlie', 'Alpha.Bravo.Charlie', 'mercuryvenusearth', 'pass;word;123', 'a,b,c,d', 'x|y|z|w',
  'some/path/here', 'back\\slash\\word', 'dots.in.a.row', 'dash-dash-dash', 'colon:separated:words', 'm/\\/\\nn', '|_|ser', '|<now',
  '|-|ello', '()rang3', 'p4$$w()rd', '2u2v^/', 'v<>', '/\\\\/\\\\', 'nnnnnn', 'NNotice', 'cr3d!t', '|)og', '><ray',
  'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',
  '0123456789012345678901234567890123456789', 'abcdefghijabcdefghijabcdefghij', 'password1password2password3password4',
  '19' + ch(0x2013) + '1' + ch(0x2013) + '2000', '1990 01 01', '20' + ch(0x3000) + '01' + ch(0x3000) + '2020',
  '!'.repeat(MAX_LENGTH), '|'.repeat(150), '1!|'.repeat(50), '4@'.repeat(100), 'a'.repeat(MAX_LENGTH), 'ab'.repeat(MAX_LENGTH / 2),
  'password'.repeat(MAX_LENGTH / 8), ch(0x1f600).repeat(MAX_LENGTH / 2), 'p@$$w0rd'.repeat(20), 'correct horse battery staple '.repeat(5),
];

const curatedWithInputs = [
  ['Maria1985!', ['María', 'García']], ['garcia.maria', ['maria', 'garcia']], ['acme2024', ['Acme Corp', 'acme']],
  ['jsmith', ['jsmith@example.com', 'jsmith', 'John', 'Smith']], ['j5m1th', ['jsmith']], ['htimsj', ['jsmith']],
  ['jsmith2jsmith2', ['jsmith']], ['johnSmith', ['john', 'smith']],
  ['john-smith-acme', ['john', 'smith', 'acme']], ['password', ['password']], ['p4ssw0rd', ['p4ssw0rd']],
  ['xQ9#zz', ['', 'xq9#zz']], ['dupdup', ['dup', 'x', 'dup']], ['İstanbul34', ['İSTANBUL']],
  [ch(0x1f600) + 'kitty' + ch(0x1f600), [ch(0x1f600) + 'kitty']], ['correcthorse', ['correct horse']],
  ['Tr0ub4dor&3', ['troubador']], ['sebastian', ['sebastián']], ['zxcvbnmqwe', ['zxcvbnm']], ['acmeacmeacme', ['acme']],
  ['4cm3', ['acme']], ['emca', ['acme']], ['ACME', ['acme']], ['xk7#q', ['XK7#Q']],
  ['onetwothree', ['one', 'two', 'three']], ['mydogmax', ['max', 'dog']],
  ['a', ['a']], ['ab', ['a', 'b']], ['hunter2', ['hunter', '2']], ['n1c0l4s', ['nicolas', 'Nicolás']],
  ['user@example.com', ['user@example.com']], ['example', ['user@example.com']],
  ['x'.repeat(40), Array.from({ length: MAX_USER_INPUTS }, (_, k) => 'x'.repeat(k + 30))],
  ['L' + 'o'.repeat(MAX_LENGTH - 1), ['l' + 'o'.repeat(MAX_LENGTH - 2), 'L' + 'o'.repeat(MAX_LENGTH - 1)]],
  ['1'.repeat(MAX_LENGTH), ['i'.repeat(MAX_LENGTH), 'l'.repeat(MAX_LENGTH), 'il'.repeat(MAX_LENGTH / 2), 'li'.repeat(MAX_LENGTH / 2)]],
  ['1!|'.repeat(80), ['il!'.repeat(80), 'lil'.repeat(80), 'iii'.repeat(80), 'lll'.repeat(80), 'ili'.repeat(80), 'lli'.repeat(80)]],
];

function serializeMatch(m) {
  const o = { pattern: m.pattern, i: m.i, j: m.j, token: m.token, guesses: m.guesses, guessesLog10: m.guessesLog10 };
  switch (m.pattern) {
    case 'dictionary':
      Object.assign(o, {
        matchedWord: m.matchedWord, rank: m.rank, dictionaryName: m.dictionaryName, reversed: m.reversed, l33t: m.l33t,
        baseGuesses: m.baseGuesses, uppercaseVariations: m.uppercaseVariations, l33tVariations: m.l33tVariations,
        subs: m.l33t ? m.subs.map((sub) => [sub.letter, sub.substitution]) : [],
      });
      break;
    case 'spatial':
      Object.assign(o, { graph: m.graph, turns: m.turns, shiftedCount: m.shiftedCount });
      break;
    case 'repeat':
      Object.assign(o, { baseToken: m.baseToken, baseGuesses: m.baseGuesses, repeatCount: m.repeatCount });
      break;
    case 'sequence':
      Object.assign(o, { sequenceName: m.sequenceName, sequenceSpace: m.sequenceSpace, ascending: m.ascending });
      break;
    case 'regex':
      Object.assign(o, { regexName: m.regexName });
      break;
    case 'date':
      Object.assign(o, { separator: m.separator, year: m.year, month: m.month, day: m.day });
      break;
    case 'wordSequence':
      Object.assign(o, {
        words: m.words, wordCount: m.wordCount, dictionaryName: m.dictionaryName, ascending: m.ascending, separators: m.separators,
      });
      break;
    default:
      break;
  }
  return o;
}

function allFinite(value) {
  if (typeof value === 'number') return Number.isFinite(value);
  if (Array.isArray(value)) return value.every(allFinite);
  if (value && typeof value === 'object') return Object.values(value).every(allFinite);
  return true;
}

const vectors = [];
const seen = new Set();
let skipped = 0;

function addVector(password, userInputs = []) {
  const key = JSON.stringify([password, userInputs]);
  if (seen.has(key) || password.length > MAX_LENGTH || !password.isWellFormed()) return;
  if (userInputs.length > MAX_USER_INPUTS || userInputs.some((input) => input.length > MAX_LENGTH || !input.isWellFormed())) return;
  seen.add(key);
  const r = zxcvbn.check(password, userInputs);
  const vector = {
    password,
    userInputs,
    guesses: r.guesses,
    guessesLog10: r.guessesLog10,
    score: r.score,
    sequence: r.sequence.map(serializeMatch),
  };
  if (!allFinite(vector)) {
    skipped++;
    return;
  }
  vectors.push(vector);
}

const allL33tCharacters = Array.from(new Set(Object.values(l33tTable).flat().join('')));
const ambiguousL33tCharacters = allL33tCharacters.filter(
  (c) => Object.values(l33tTable).filter((substitutions) => substitutions.includes(c)).length >= 2,
);

function l33tNoise(length, pool = allL33tCharacters) {
  let s = '';
  while (s.length < length) s += pick(pool);
  return s.slice(0, length);
}

function slice(password) {
  const characters = Array.from(password);
  const length = Math.min(characters.length, int(2, 8));
  const start = int(0, characters.length - length);
  return characters.slice(start, start + length).join('');
}

function userInputsFor(password) {
  const inputs = [];
  const count = int(1, 4);
  for (let k = 0; k < count; k++) {
    const r = random();
    if (r < 0.5) inputs.push(slice(password));
    else if (r < 0.65) inputs.push(slice(password).toUpperCase());
    else if (r < 0.85) inputs.push(word());
    else if (r < 0.95) inputs.push(randomChars());
    else inputs.push('');
  }
  return inputs;
}

for (const password of curated) addVector(password);
for (const [password, userInputs] of curatedWithInputs) addVector(password, userInputs);
for (const length of [24, 48, 96, 128, 160, 192, MAX_LENGTH, MAX_LENGTH]) addVector(l33tNoise(length));
for (const length of [64, 128, 192, MAX_LENGTH, MAX_LENGTH]) addVector(l33tNoise(length, ambiguousL33tCharacters));
for (let k = 0; k < generatedCount; k++) {
  const password = generatePassword();
  addVector(password, chance(0.3) ? userInputsFor(password) : []);
}

writeFileSync(outFile, JSON.stringify({
  versions,
  referenceYear,
  maxLength: MAX_LENGTH,
  maxUserInputs: MAX_USER_INPUTS,
  seed,
  skippedNonFinite: skipped,
  l33tTable,
  dictionaries: Object.keys(dictionary),
  graphs: Object.keys(graphs),
  vectors,
}));
console.log(`wrote ${vectors.length} vectors (skipped ${skipped}), reference year ${referenceYear}`);
