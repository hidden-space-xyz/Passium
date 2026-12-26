import { writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { existingPath, outputDirectory } from './repository-paths.mjs';
import { loadZxcvbnTs } from './zxcvbn-ts.mjs';

const [, , modulesArg, outArg] = process.argv;
if (!modulesArg || !outArg) {
  console.error('usage: node export-data.mjs <zxcvbn-ts-node-modules-dir> <out-dir>');
  process.exit(2);
}

const modulesDir = existingPath(modulesArg, 'zxcvbn-ts-node-modules-dir');
const outDir = outputDirectory(outArg, 'out-dir');
const { dictionary, graphs } = loadZxcvbnTs(modulesDir);
const lists = Object.keys(dictionary).map((name) => ({ name, words: dictionary[name].map((word) => String(word)) }));
const graphList = Object.keys(graphs).map((name) => ({
  name,
  keys: Object.keys(graphs[name]).map((key) => ({ key, neighbors: graphs[name][key] })),
}));

writeFileSync(join(outDir, 'zxcvbn-ts-dictionaries.json'), JSON.stringify(lists));
writeFileSync(join(outDir, 'zxcvbn-ts-graphs.json'), JSON.stringify(graphList));
const words = lists.reduce((sum, list) => sum + list.words.length, 0);
console.log(`exported ${lists.length} dictionaries (${words} words) and ${graphList.length} graphs to ${outDir}`);
