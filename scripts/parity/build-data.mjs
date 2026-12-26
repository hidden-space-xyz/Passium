import { createHash } from 'node:crypto';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { brotliCompressSync, brotliDecompressSync, constants } from 'node:zlib';
import { existingPath, outputFile } from './repository-paths.mjs';
import { loadZxcvbnTs } from './zxcvbn-ts.mjs';

const MAGIC_AND_KIND = 'PSM1ZXCV';
const HEADER_LENGTH = 12;
const FORMAT_VERSION = 2;
const MAX_PAYLOAD_LENGTH = 64 * 1024 * 1024;
const MAX_ENCODED_WORD_LENGTH = 255;
const NULL_NEIGHBOR = 0xff;
const EXPECTED_GRAPHS = ['azerty', 'dvorak', 'jcuken', 'keypad', 'keypadMac', 'qwerty', 'qwertz'];

class PayloadWriter {
  #buffer = Buffer.allocUnsafe(MAX_PAYLOAD_LENGTH);
  #length = 0;

  uint8(value) {
    this.#length = this.#buffer.writeUInt8(value, this.#length);
  }

  uint16(value) {
    this.#length = this.#buffer.writeUInt16LE(value, this.#length);
  }

  int32(value) {
    this.#length = this.#buffer.writeInt32LE(value, this.#length);
  }

  bytes(values) {
    this.#buffer.set(values, this.#length);
    this.#length += values.length;
  }

  shortAscii(text) {
    if (!/^[\x20-\x7e]{1,255}$/.test(text)) {
      throw new Error(`'${text}' is not a printable ASCII name of 1 to 255 characters`);
    }
    this.uint8(text.length);
    this.bytes(Buffer.from(text, 'latin1'));
  }

  toBuffer() {
    return this.#buffer.subarray(0, this.#length);
  }
}

function encodeWord(word) {
  const bytes = [];
  for (let k = 0; k < word.length; k++) {
    const unit = word.charCodeAt(k);
    if (unit < 0x80) {
      bytes.push(unit);
    } else if (unit < 0x2000) {
      bytes.push(0x80 | (unit >> 7), unit & 0x7f);
    } else {
      bytes.push(0xc0 | (unit >> 14), (unit >> 7) & 0x7f, unit & 0x7f);
    }
  }
  if (bytes.length > MAX_ENCODED_WORD_LENGTH) {
    throw new Error(`Dictionary word '${word}' is too long`);
  }
  return bytes;
}

function indexWords(lists) {
  const hitsByWord = new Map();
  lists.forEach((words, dictionary) => {
    words.forEach((entry, position) => {
      const word = String(entry);
      if (word === '') {
        return;
      }
      let hits = hitsByWord.get(word);
      if (!hits) {
        hits = [];
        hitsByWord.set(word, hits);
      }
      const rank = position + 1;
      const last = hits.at(-1);
      if (last?.dictionary === dictionary) {
        last.rank = rank;
      } else {
        hits.push({ dictionary, rank });
      }
    });
  });
  return hitsByWord;
}

function writeWords(writer, hitsByWord) {
  writer.int32(hitsByWord.size);
  let previous = [];
  for (const word of [...hitsByWord.keys()].sort()) {
    const bytes = encodeWord(word);
    let shared = 0;
    while (shared < previous.length && shared < bytes.length && previous[shared] === bytes[shared]) {
      shared++;
    }
    writer.uint8(shared);
    writer.uint8(bytes.length - shared);
    writer.bytes(bytes.slice(shared));
    const hits = hitsByWord.get(word);
    writer.uint16(hits.length);
    for (const { dictionary, rank } of hits) {
      writer.uint16(dictionary);
      writer.int32(rank);
    }
    previous = bytes;
  }
}

function writeGraph(writer, name, graph) {
  const keys = Object.keys(graph);
  const slotCount = graph[keys[0]].length;
  writer.shortAscii(name);
  writer.uint8(slotCount);
  writer.uint16(keys.length);
  for (const key of keys) {
    if (key.length !== 1 || graph[key].length !== slotCount) {
      throw new Error(`Graph '${name}' has an invalid key '${key}'`);
    }
    writer.uint16(key.charCodeAt(0));
    for (const neighbor of graph[key]) {
      if (neighbor === null) {
        writer.uint8(NULL_NEIGHBOR);
        continue;
      }
      if (neighbor.length === 0 || neighbor.length >= NULL_NEIGHBOR) {
        throw new Error(`Graph '${name}' has an empty or too long neighbor of '${key}'`);
      }
      writer.uint8(neighbor.length);
      for (let k = 0; k < neighbor.length; k++) {
        writer.uint16(neighbor.charCodeAt(k));
      }
    }
  }
}

function serialize(dictionary, hitsByWord, graphs) {
  const names = Object.keys(dictionary);
  const graphNames = Object.keys(graphs);
  if (names.length === 0 || graphNames.join() !== EXPECTED_GRAPHS.join()) {
    throw new Error('Unexpected dictionary or adjacency graph set');
  }
  const writer = new PayloadWriter();
  writer.uint16(FORMAT_VERSION);
  writer.uint16(names.length);
  names.forEach((name) => writer.shortAscii(name));
  writeWords(writer, hitsByWord);
  writer.uint8(graphNames.length);
  graphNames.forEach((name) => writeGraph(writer, name, graphs[name]));
  return writer.toBuffer();
}

function createHeader(payload) {
  const header = Buffer.alloc(HEADER_LENGTH);
  header.write(MAGIC_AND_KIND, 'latin1');
  header.writeUInt32LE(payload.length, MAGIC_AND_KIND.length);
  return header;
}

function pack(payload) {
  const compressed = brotliCompressSync(payload, {
    params: {
      [constants.BROTLI_PARAM_QUALITY]: 11,
      [constants.BROTLI_PARAM_LGWIN]: 24,
      [constants.BROTLI_PARAM_SIZE_HINT]: payload.length,
    },
  });
  return Buffer.concat([createHeader(payload), compressed]);
}

function holdsPayload(container, payload) {
  if (!container.subarray(0, HEADER_LENGTH).equals(createHeader(payload))) {
    return false;
  }
  try {
    return brotliDecompressSync(container.subarray(HEADER_LENGTH)).equals(payload);
  } catch {
    return false;
  }
}

function digestSource(container) {
  const digest = [...createHash('sha256').update(container).digest()].map((value) => `0x${value.toString(16).padStart(2, '0')},`);
  const rows = [];
  for (let row = 0; row < digest.length; row += 8) {
    rows.push(`        ${digest.slice(row, row + 8).join(' ')}`);
  }
  return [
    'namespace Passium.Internal.Data;',
    '',
    'internal static class EmbeddedResourceDigests',
    '{',
    '    public static ReadOnlySpan<byte> Zxcvbn =>',
    '    [',
    ...rows,
    '    ];',
    '}',
    '',
  ].join('\n');
}

const [, , modulesArg, dataArg, digestArg] = process.argv;
if (!modulesArg || !dataArg || !digestArg) {
  console.error('usage: node build-data.mjs <zxcvbn-ts-node-modules-dir> <zxcvbn.bin> <EmbeddedResourceDigests.cs>');
  process.exit(2);
}

const { dictionary, graphs } = loadZxcvbnTs(existingPath(modulesArg, 'zxcvbn-ts-node-modules-dir'));
const dataFile = outputFile(dataArg, 'zxcvbn.bin');
const digestFile = outputFile(digestArg, 'EmbeddedResourceDigests.cs');
const hitsByWord = indexWords(Object.values(dictionary));
const payload = serialize(dictionary, hitsByWord, graphs);
console.log(`${Object.keys(dictionary).length} dictionaries, ${hitsByWord.size} distinct words, ${Object.keys(graphs).length} graphs, ${payload.length} bytes`);

let container = existsSync(dataFile) ? readFileSync(dataFile) : Buffer.alloc(0);
if (holdsPayload(container, payload)) {
  console.log(`${dataFile} already holds this data`);
} else {
  container = pack(payload);
  if (!holdsPayload(container, payload)) {
    throw new Error('The compressed data did not survive a round trip');
  }
  writeFileSync(dataFile, container);
  console.log(`wrote ${container.length} bytes to ${dataFile}`);
}
writeFileSync(digestFile, digestSource(container));
console.log(`wrote the SHA-256 digest to ${digestFile}`);
