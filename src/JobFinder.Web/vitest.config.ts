import { coverageConfigDefaults, defineConfig } from 'vitest/config';

// Basado en svp-web. Timeouts holgados: un gate inestable enseña a re-ejecutar en vez de leer el fallo.
export default defineConfig({
  test: {
    testTimeout: 20000,
    hookTimeout: 20000,
    coverage: {
      reporter: ['text', 'html'],
      exclude: [
        // Repetir los defaults es obligatorio: `exclude` los reemplaza.
        ...coverageConfigDefaults.exclude,
        // Salida de ng-openapi-gen: su gate es api:check, no los tests.
        'src/app/api/generated/**',
      ],
      thresholds: { lines: 60, functions: 60, statements: 60, branches: 50 },
    },
  },
});
