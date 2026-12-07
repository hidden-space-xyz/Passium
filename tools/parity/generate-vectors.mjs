import { createRequire } from 'node:module';
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';

const [, , packageDir, outFile, countArg, seedArg] = process.argv;
if (!packageDir || !outFile) {
  console.error('usage: node generate-vectors.mjs <zxcvbn-package-dir> <out-file> [generated-count] [seed]');
  process.exit(2);
}

const require = createRequire(import.meta.url);
const zxcvbn = require(resolve(packageDir, 'lib/main.js'));
const scoring = require(resolve(packageDir, 'lib/scoring.js'));
const frequencyLists = require(resolve(packageDir, 'lib/frequency_lists.js'));
const adjacencyGraphs = require(resolve(packageDir, 'lib/adjacency_graphs.js'));
const generatedCount = Number.parseInt(countArg ?? '4000', 10);
const seed = Number.parseInt(seedArg ?? '5920030', 10);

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

const listNames = Object.keys(frequencyLists);
const l33tTable = {
  a: ['4', '@'], b: ['8'], c: ['(', '{', '[', '<'], e: ['3'], g: ['6', '9'], i: ['1', '!', '|'],
  l: ['1', '|', '7'], o: ['0'], s: ['$', '5'], t: ['+', '7'], x: ['%'], z: ['2'],
};

function word() {
  const list = frequencyLists[pick(listNames)];
  const limit = chance(0.6) ? Math.min(list.length, 2000) : list.length;
  return list[int(0, limit - 1)];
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
const reverse = (w) => w.split('').reverse().join('');

function dictionaryToken() {
  let w = word();
  if (chance(0.35)) w = capitalize(w);
  if (chance(0.25)) w = l33tify(w);
  if (chance(0.12)) w = reverse(w);
  return w;
}

function digits() {
  let s = '';
  const n = int(1, 4);
  for (let k = 0; k < n; k++) s += String(int(0, 9));
  return s;
}

const year = () => String(int(1900, 2049));

function date() {
  const d = int(1, 31);
  const m = int(1, 12);
  const y = int(1940, 2049);
  const separator = pick(['', '', '/', '-', '.', '_', ' ', '\\']);
  const pad = (v) => (chance(0.5) ? String(v).padStart(2, '0') : String(v));
  const yy = chance(0.5) ? String(y) : String(y % 100).padStart(2, '0');
  const order = int(0, 2);
  const parts = order === 0 ? [pad(d), pad(m), yy] : order === 1 ? [pad(m), pad(d), yy] : [yy, pad(m), pad(d)];
  return parts.join(separator);
}

function keyboardWalk() {
  const graph = adjacencyGraphs[pick(Object.keys(adjacencyGraphs))];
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
  const base = chance(0.4) ? pick(['a', 'z', '1', '!', 'ab', 'abc', '123', 'xy', 'Ab1']) : dictionaryToken().slice(0, int(1, 4));
  return base.repeat(int(2, 4));
}

function sequenceToken() {
  const alphabet = pick([
    'abcdefghijklmnopqrstuvwxyz', 'ABCDEFGHIJKLMNOPQRSTUVWXYZ', '0123456789',
    'αβγδεζηθικλμνξοπρστυφχψω', 'абвгдежзийклмнопрстуфхцчшщ',
  ]);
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

function unicodeChars() {
  const pool = ['é', 'ñ', 'ü', 'ç', 'ß', 'ø', 'É', 'Ñ', 'Ü', 'ж', 'я', 'λ', 'π', '中', '文', '日', '本', '€', '£', '¿', '¡', '😀', '🔑'];
  let s = '';
  const n = int(1, 5);
  for (let k = 0; k < n; k++) s += pick(pool);
  return s;
}

const generators = [
  [dictionaryToken, 40], [digits, 10], [year, 6], [date, 8], [keyboardWalk, 10],
  [repeatToken, 6], [sequenceToken, 6], [randomChars, 10], [unicodeChars, 4],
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

const separators = ['', '', '', ' ', '.', '_', '-', '!', '@', '#', '1', '123'];

function generatePassword() {
  const tokens = int(1, 4);
  let s = '';
  for (let k = 0; k < tokens; k++) {
    if (k > 0) s += pick(separators);
    s += generator()();
  }
  if (chance(0.05)) {
    const target = int(40, 110);
    while (s.length < target) s += generator()();
  }
  return s;
}

function userInputs() {
  if (!chance(0.15)) return [];
  const n = int(1, 4);
  const extra = ['john', 'Smith', 'alice.martinez@example.org', 'Contoso', 'BankOfNowhere', '1985', 'jdoe85', 'acme'];
  return Array.from({ length: n }, () => (chance(0.5) ? capitalize(word()) : pick(extra)));
}

const curated = [
  '', 'a', 'A', '1', 'aa', 'zxcvbn', 'qwER43@!', 'Tr0ub4dour&3', 'correcthorsebatterystaple', 'coRrecth0rseba++ery9.23.2007staple$',
  'p@ssword', 'p@$$word', '123456', '123456789', '11111111', 'zxcvbnm,./', 'love88', 'angel08', 'monkey13', 'iloveyou',
  'woaini', 'wang', 'tianya', 'zhang198822', 'li4478', 'a6a4Aa8a', 'b6b4Bb8b', 'z6z4Zz8z', 'aiIl1|4', 'ryanhunter2000',
  'rianhunter2000', 'asdfghju7654rewq', 'AOEUIDHG&*()LS_', '12345678', 'defghi6789', 'rosebud', 'Rosebud', 'ROSEBUD', 'rosebuD',
  'ros3bud99', 'r0s3bud99', 'R0$38uD99', 'verlineVANDERMARK', 'eheuczkqyq', 'rWibMFACxAUGZmxhVncy', 'Ba9ZyWABu99[BK#6MBgbH88Tofv)vs$w',
  'password', 'Password1', 'P@ssw0rd', 'P@ssw0rd!', 'drowssap', 'DROWSSAP', 'qwerty', 'qwertyuiop', '1qaz2wsx', '1qaz2wsx3edc',
  'zaq12wsx', 'abc123', 'abcabcabc', 'aaaaaa', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa', '1234567890', '9876543210', 'abcdefghijklmnopqrstuvwxyz',
  'zyxwvu', 'acegikmoqsuwy', '13579', '97531', '1991', '2016', '1990', '2013', '2026', '01/01/1991', '13.05.2015', '2015_06_04',
  '111504', '1191', '11111991', '19911111', '1-1-91', '9 11 2001', '12\\25\\1999', 'neverforget13/3/1997', 'thx1138', 'ScoRpi0ns',
  'do you know', 'D0g..................', 'abcdabcdabcd', 'aabaab', 'aabaabaabaab', 'ab12ab12ab12', '789456123', '/*-+', '7412369', '159753',
  'aoeuidhtns', ',.pyfgcrl', 'qwertzuiop', 'azertyuiop', '!@#$%^&*()', '~!@#$%^&*()_+', 'QWERTYUIOP{}|', 'hjkl', 'jjjjjjjj',
  'superman', 'batman', 'Batman123', 'b4tm4n', 'n4mt4b', 'maria', 'MARIA1985', 'garcia', 'smith', 'Smith2020', 'johnsmith',
  'contraseña', 'contraseña123', 'mañana2024', 'Ünïcödé', 'пароль', 'пароль123', '密码123456', '😀😀😀😀', '🔑🔑password', 'Ñandú99',
  'abc\n123', 'abc\r\nabc\r\nabc', 'line line ', 'tab\ttab\ttab', '    ', 'a b c d e f', 'the quick brown fox jumps',
  'Th3Qu1ckBr0wnF0x', 'ilovemydog', 'ilovemydog2024!', 'iloveyou4ever', 'letmein', 'letmein!', 'trustno1', 'TrustNo1!',
  'constructor', 'Constructor1', 'toString', 'valueOf', 'hasownproperty', 'tostring',
  'xkcd936', 'Xk7#pQ9!mL2$vR', '4bR!9qZ@2wE#', 'Zt8$Lp3^Wq6&', 'Mb-41-Rz-92', 'qwe123qwe123', '1q2w3e4r5t', 'q1w2e3r4t5',
  'aaaaaaaaaa1', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',
  '0123456789012345678901234567890123456789', 'abcdefghijabcdefghijabcdefghij', 'password1password2password3password4',
  '19–1–2000', '1990 01 01', '20　01　2020',
];

const curatedWithInputs = [
  ['johnsmith2024', ['John', 'Smith', 'john@example.com']],
  ['contoso2026!', ['contoso', 'Contoso Bank']],
  ['nhoj1985', ['john', '1985']],
  ['ac3me', ['acme']],
  ['AliceMartinez', ['alice', 'martinez', 'alice.martinez@example.org']],
  ['bob', ['bob', 'bob']],
  ['bobalice', ['alice', 'bob', 'alice']],
  ['p4ssw0rdtest', ['test', 'Password']],
  ['', ['empty']],
  ['qwerty', ['qwerty']],
];

function serializeMatch(m) {
  const o = { pattern: m.pattern, i: m.i, j: m.j, token: m.token, guesses: m.guesses, guesses_log10: m.guesses_log10 };
  switch (m.pattern) {
    case 'dictionary':
      Object.assign(o, {
        matched_word: m.matched_word, rank: m.rank, dictionary_name: m.dictionary_name, reversed: m.reversed, l33t: m.l33t,
        base_guesses: m.base_guesses, uppercase_variations: m.uppercase_variations, l33t_variations: m.l33t_variations,
        sub: m.l33t ? Object.entries(m.sub) : [],
      });
      break;
    case 'spatial':
      Object.assign(o, { graph: m.graph, turns: m.turns, shifted_count: m.shifted_count });
      break;
    case 'repeat':
      Object.assign(o, {
        base_token: m.base_token, base_guesses: m.base_guesses, repeat_count: m.repeat_count,
        base_matches: m.base_matches.map(serializeMatch),
      });
      break;
    case 'sequence':
      Object.assign(o, { sequence_name: m.sequence_name, sequence_space: m.sequence_space, ascending: m.ascending });
      break;
    case 'regex':
      Object.assign(o, { regex_name: m.regex_name });
      break;
    case 'date':
      Object.assign(o, { separator: m.separator, year: m.year, month: m.month, day: m.day });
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

const l33tClass = { c: '[c({[<]', o: '[o0]', s: '[s$5]', t: '[t+7]' };
const prototypePattern = (word) => new RegExp(word.split('').map((c) => l33tClass[c] ?? c).join(''), 'i');
const prototypeKeys = ['constructor', '__proto__'].flatMap((w) => [prototypePattern(w), prototypePattern(w.split('').reverse().join(''))]);
const unsafeForReference = (s) => prototypeKeys.some((rx) => rx.test(s));
const vectors = [];
const seen = new Set();
let skipped = 0;

function addVector(password, inputs) {
  const key = JSON.stringify([password, inputs]);
  if (seen.has(key)) return;
  seen.add(key);
  if (unsafeForReference(password) || inputs.some(unsafeForReference)) {
    skipped++;
    return;
  }
  const r = zxcvbn(password, inputs);
  const vector = {
    password,
    user_inputs: inputs,
    guesses: r.guesses,
    guesses_log10: r.guesses_log10,
    score: r.score,
    crack_times_seconds: r.crack_times_seconds,
    feedback: r.feedback,
    sequence: r.sequence.map(serializeMatch),
  };
  if (!allFinite(vector)) {
    skipped++;
    return;
  }
  vectors.push(vector);
}

for (const password of curated) addVector(password, []);
for (const [password, inputs] of curatedWithInputs) addVector(password, inputs);
for (let k = 0; k < generatedCount; k++) addVector(generatePassword(), userInputs());

mkdirSync(dirname(resolve(outFile)), { recursive: true });
writeFileSync(outFile, JSON.stringify({
  zxcvbn_version: '4.4.2',
  reference_year: scoring.REFERENCE_YEAR,
  seed,
  excluded_reference_bug: skipped,
  vectors,
}));
console.log(`wrote ${vectors.length} vectors (skipped ${skipped}), reference year ${scoring.REFERENCE_YEAR}`);
