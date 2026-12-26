import { mkdirSync, realpathSync } from 'node:fs';
import { basename, dirname, join, resolve, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const repositoryRoot = realpathSync(fileURLToPath(new URL('../..', import.meta.url)));

function insideRepository(path, argument) {
  if (path !== repositoryRoot && !path.startsWith(repositoryRoot + sep)) {
    throw new Error(`${argument} '${path}' is outside the repository ${repositoryRoot}`);
  }
  return path;
}

export function existingPath(path, argument) {
  return insideRepository(realpathSync(path), argument);
}

export function outputDirectory(path, argument) {
  mkdirSync(insideRepository(resolve(path), argument), { recursive: true });
  return existingPath(path, argument);
}

export function outputFile(path, argument) {
  const file = insideRepository(resolve(path), argument);
  return join(outputDirectory(dirname(file), argument), basename(file));
}
