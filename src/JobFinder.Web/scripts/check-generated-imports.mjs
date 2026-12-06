import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';

const RELATIVE_IMPORT = /from '(\.{1,2}\/[^']+)'/g;

function listTypeScriptFiles(dir) {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
    const fullPath = join(dir, entry.name);
    if (entry.isDirectory()) return listTypeScriptFiles(fullPath);
    return entry.name.endsWith('.ts') ? [fullPath] : [];
  });
}

/** Imprime los imports relativos del código generado que no resuelven a un archivo. */
export function reportUnresolvedImports(generatedDir) {
  const unresolved = [];
  for (const file of listTypeScriptFiles(generatedDir)) {
    for (const [, specifier] of readFileSync(file, 'utf8').matchAll(RELATIVE_IMPORT)) {
      const target = resolve(dirname(file), specifier);
      if (!existsSync(`${target}.ts`) && !existsSync(join(target, 'index.ts'))) {
        unresolved.push(`${file}: '${specifier}'`);
      }
    }
  }
  for (const line of unresolved) console.error(`Import sin resolver en código generado → ${line}`);
  return unresolved.length === 0;
}
