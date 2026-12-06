// Drift check del cliente generado: regenera en un directorio temporal y lo compara con el
// versionado. No depende de git (funciona antes del primer commit y con archivos sin rastrear).
// Exit: 0 al día · 1 desactualizado · 2 no se pudo generar.
import { existsSync, mkdtempSync, readdirSync, readFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, relative, sep } from 'node:path';
import { GENERATED_DIR, generate } from './generate.mjs';

const fresh = mkdtempSync(join(tmpdir(), 'jf-api-check-'));
generate(fresh);

const list = (root) =>
  existsSync(root)
    ? readdirSync(root, { recursive: true, withFileTypes: true })
        .filter((entry) => entry.isFile())
        .map((entry) => relative(root, join(entry.parentPath, entry.name)).split(sep).join('/'))
        .sort()
    : [];
const read = (root, file) => readFileSync(join(root, file), 'utf8').replace(/\r\n/g, '\n');

const expected = list(fresh);
const actual = list(GENERATED_DIR);
const problems = [
  ...expected.filter((file) => !actual.includes(file)).map((file) => `falta: ${file}`),
  ...actual.filter((file) => !expected.includes(file)).map((file) => `sobra: ${file}`),
  ...expected
    .filter((file) => actual.includes(file) && read(fresh, file) !== read(GENERATED_DIR, file))
    .map((file) => `distinto: ${file}`),
];

if (problems.length > 0) {
  console.error('El cliente generado no coincide con openapi/jobfinder-api.json:');
  for (const problem of problems) console.error(`  ${problem}`);
  console.error('Corre: npm run generate');
  process.exit(1);
}
console.log('Cliente OpenAPI al día.');
