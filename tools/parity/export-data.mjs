import { createRequire } from 'node:module';
import { mkdirSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const [, , packageDir, outDir] = process.argv;
if (!packageDir || !outDir) {
  console.error('usage: node export-data.mjs <zxcvbn-package-dir> <out-dir>');
  process.exit(2);
}

const require = createRequire(import.meta.url);
const frequencyLists = require(resolve(packageDir, 'lib/frequency_lists.js'));
const adjacencyGraphs = require(resolve(packageDir, 'lib/adjacency_graphs.js'));

const lists = Object.keys(frequencyLists).map((name) => ({ name, words: frequencyLists[name] }));
const graphs = Object.keys(adjacencyGraphs).map((name) => ({
  name,
  keys: Object.keys(adjacencyGraphs[name]).map((key) => ({ key, neighbors: adjacencyGraphs[name][key] })),
}));

mkdirSync(outDir, { recursive: true });
writeFileSync(join(outDir, 'zxcvbn-frequency-lists.json'), JSON.stringify(lists));
writeFileSync(join(outDir, 'zxcvbn-adjacency-graphs.json'), JSON.stringify(graphs));
console.log(`exported ${lists.length} lists and ${graphs.length} graphs to ${outDir}`);
