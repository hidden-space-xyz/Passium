import { createRequire } from 'node:module';
import { join, resolve } from 'node:path';

export const LANGUAGES = [
  'common', 'ar', 'cs', 'da-dk', 'de', 'en', 'es-es', 'fa', 'fi', 'fr', 'hr', 'id',
  'it', 'ja', 'ko', 'ku', 'nl-be', 'pl', 'pt-br', 'ro', 'ru', 'th', 'tr', 'zh',
];

export const MAX_LENGTH = 256;
export const MAX_USER_INPUTS = 16;

export function loadZxcvbnTs(modulesDir) {
  const require = createRequire(join(resolve(modulesDir), 'package.json'));
  const core = require('@zxcvbn-ts/core');
  const dictionary = {};
  let graphs;
  for (const language of LANGUAGES) {
    const pack = require(`@zxcvbn-ts/language-${language}`);
    for (const [name, words] of Object.entries(pack.dictionary)) {
      if (Object.hasOwn(dictionary, name)) {
        throw new Error(`Dictionary ${name} is defined twice`);
      }
      dictionary[name] = words;
    }
    if (pack.adjacencyGraphs) {
      if (graphs) {
        throw new Error('Adjacency graphs are defined twice');
      }
      graphs = pack.adjacencyGraphs;
    }
  }
  if (!graphs) {
    throw new Error('No adjacency graphs found');
  }
  const versions = Object.fromEntries(
    ['core', ...LANGUAGES.map((language) => `language-${language}`)].map((name) => [
      `@zxcvbn-ts/${name}`,
      require(`@zxcvbn-ts/${name}/package.json`).version,
    ]),
  );
  return { core, dictionary, graphs, versions };
}
