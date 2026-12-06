// Genera el cliente HTTP desde openapi/jobfinder-api.json (exportado por el build de la API, ADR-005).
// Configuración tomada de svp-web (codegen/<módulo>.json). Uso:
//   node scripts/generate.mjs              → escribe en src/app/api/generated
//   node scripts/generate.mjs --out <dir>  → escribe en otro directorio (lo usa api-check.mjs)
import { execFileSync } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { reportUnresolvedImports } from './check-generated-imports.mjs';

const require = createRequire(import.meta.url);
const CONFIG = 'codegen/api.json';
export const GENERATED_DIR = 'src/app/api/generated';

export function generate(outputDir) {
  const config = JSON.parse(readFileSync(CONFIG, 'utf8'));
  if (!existsSync(config.input)) {
    console.error(`No existe ${config.input}. Compila la API primero: dotnet build JobFinder.slnx`);
    process.exit(2);
  }

  // Config temporal con la salida pedida y rutas absolutas.
  const { $schema: _schema, ...options } = config;
  const tempConfig = join(mkdtempSync(join(tmpdir(), 'jf-codegen-')), 'api.json');
  writeFileSync(
    tempConfig,
    JSON.stringify({ ...options, input: resolve(config.input), output: resolve(outputDir) }),
  );

  // Binario directo en vez de npx: en svp-web npx costaba ~600 ms extra por invocación.
  const pkgPath = require.resolve('ng-openapi-gen/package.json');
  const bin = join(dirname(pkgPath), require(pkgPath).bin['ng-openapi-gen']);
  execFileSync(process.execPath, [bin, '--config', tempConfig], {
    stdio: ['ignore', 'ignore', 'inherit'],
  });

  // ng-openapi-gen importa un modelo por cada $ref aunque no lo haya escrito; el drift check no lo
  // detecta porque regenerar reproduce el mismo import roto (svp-web, SVP-145).
  if (!reportUnresolvedImports(resolve(outputDir))) process.exit(1);
}

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  const outIndex = process.argv.indexOf('--out');
  const out = outIndex > -1 ? process.argv[outIndex + 1] : GENERATED_DIR;
  generate(out);
  console.log(`Cliente generado en ${out}`);
}
