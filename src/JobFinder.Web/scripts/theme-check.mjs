// Chequeo de la paleta Selrole (src/styles.css) y del tema de Material (src/material-theme.scss).
// Lo que jsdom no ve: contraste WCAG de los pares de tokens que la app usa como texto, en claro y en
// oscuro, y que Material tome sus colores de esos tokens. Lo corre verify.
// Exit: 0 bien · 1 algún par o reemplazo falla · 2 no se pudo leer.
import { readFileSync } from 'node:fs';

const AA = 4.5; // texto normal
const AA_LARGE = 3; // texto grande o en negrita (>= 18.66 px en negrita)

let css;
let scss;
try {
  css = readFileSync('src/styles.css', 'utf8');
  scss = readFileSync('src/material-theme.scss', 'utf8');
} catch (error) {
  console.error(`theme-check: no se pudo leer el tema (${error.message})`);
  process.exit(2);
}

/** Tokens --selrole-* del primer bloque que empieza con `selector`. */
function tokens(selector) {
  const start = css.indexOf(selector);
  if (start < 0) {
    console.error(`theme-check: no se encontró el bloque ${selector}`);
    process.exit(2);
  }
  const block = css.slice(start, css.indexOf('}', start));
  return Object.fromEntries(
    [...block.matchAll(/--selrole-([a-z-]+):\s*(#[0-9a-fA-F]{6})/g)].map((m) => [m[1], m[2]]),
  );
}

const light = tokens(':root {');
const dark = { ...light, ...tokens("[data-theme='dark'] {") };

const rgb = (hex) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));
const luminance = (hex) => {
  const [r, g, b] = rgb(hex).map((v) => {
    const c = v / 255;
    return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
};
const contrast = (a, b) => {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
};
/** Color `fg` al `alpha` sobre `bg`: lo que pinta Tailwind con `bg-success/15`. */
const mix = (fg, bg, alpha) =>
  '#' +
  rgb(fg)
    .map((v, i) =>
      Math.round(alpha * v + (1 - alpha) * rgb(bg)[i])
        .toString(16)
        .padStart(2, '0'),
    )
    .join('');

// [texto, fondo, mínimo, dónde se usa]. Un fondo "x/15" es el token x al 15 % sobre surface.
const pairs = [
  ['text-primary', 'bg', AA, 'texto principal'],
  ['text-primary', 'surface', AA, 'texto en tarjetas'],
  ['text-secondary', 'bg', AA, 'texto secundario'],
  ['text-secondary', 'surface', AA, 'etiquetas en tarjetas'],
  ['primary', 'bg', AA, 'enlaces y botones de texto'],
  ['primary', 'surface', AA, 'enlaces en tarjetas'],
  ['text-on-primary', 'primary-solid', AA, 'botones con relleno'],
  ['text-primary', 'primary-soft', AA, 'enlace activo de la navegación'],
  ['accent-ink', 'accent-soft', AA, 'badges de coincidencia'],
  ['success-ink', 'success/15', AA, 'insignia "Healthy"'],
  ['warning-ink', 'warning/15', AA, 'insignia "Archivado"'],
  ['error-ink', 'error/10', AA, 'mensajes de error'],
  ['text-on-primary', 'error-solid', AA, 'botones destructivos'],
  ['text-primary', 'surface-muted', AA, 'marcas "Oculta" y "Empresa bloqueada"'],
  ['info-ink', 'info/15', AA, 'avisos informativos'],
  [
    'text-on-primary',
    'accent-solid',
    AA_LARGE,
    'relleno de acento: solo texto grande o en negrita',
  ],
];

const failures = [];
for (const [theme, t] of [
  ['claro', light],
  ['oscuro', dark],
]) {
  for (const [fg, bg, min, use] of pairs) {
    const [base, alpha] = bg.split('/');
    const fgHex = t[fg];
    const bgHex = alpha ? mix(t[base], t.surface, Number(alpha) / 100) : t[bg];
    if (!fgHex || !bgHex) {
      failures.push(`${theme}: falta el token ${fgHex ? bg : fg} (${use})`);
      continue;
    }
    const ratio = contrast(fgHex, bgHex);
    if (ratio < min) {
      failures.push(
        `${theme}: ${fg} sobre ${bg} = ${ratio.toFixed(2)}:1, mínimo ${min}:1 (${use})`,
      );
    }
  }
}

// Material toma sus colores de la paleta (ADR-006): sin estos reemplazos vuelven sus grises y el
// azul de relleno como texto en modo oscuro.
const required = [
  'primary: var(--selrole-primary-solid)',
  'surface: var(--selrole-surface)',
  'surface-variant: var(--selrole-surface-muted)',
  'on-surface: var(--selrole-text-primary)',
  'outline-variant: var(--selrole-border)',
  'text-label-text-color: var(--selrole-primary)',
  'outlined-label-text-color: var(--selrole-primary)',
];
for (const line of required) {
  if (!scss.includes(line)) failures.push(`material-theme.scss: falta "${line}"`);
}

if (failures.length > 0) {
  console.error('theme-check: la paleta no cumple:\n  ' + failures.join('\n  '));
  process.exit(1);
}
console.log(
  `theme-check: ${pairs.length} pares en claro y oscuro y ${required.length} reemplazos de Material, bien.`,
);
