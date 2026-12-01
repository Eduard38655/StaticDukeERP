/**
 * Código de barras Code 128 (subconjuntos B y C) para las etiquetas de productos. El legacy usaba FoxBarcode;
 * aquí se genera el patrón de barras en el cliente para dibujarlo como SVG sin dependencias.
 */

// Anchos barra/espacio de los 107 símbolos (0-102 datos, 103-105 inicio A/B/C, 106 parada).
export const CODE128_PATTERNS = [
  '212222', '222122', '222221', '121223', '121322', '131222', '122213', '122312', '132212', '221213',
  '221312', '231212', '112232', '122132', '122231', '113222', '123122', '123221', '223211', '221132',
  '221231', '213212', '223112', '312131', '311222', '321122', '321221', '312212', '322112', '322211',
  '212123', '212321', '232121', '111323', '131123', '131321', '112313', '132113', '132311', '211313',
  '231113', '231311', '112133', '112331', '132131', '113123', '113321', '133121', '313121', '211331',
  '231131', '213113', '213311', '213131', '311123', '311321', '331121', '312113', '312311', '332111',
  '314111', '221411', '431111', '111224', '111422', '121124', '121421', '141122', '141221', '112214',
  '112412', '122114', '122411', '142112', '142211', '241211', '221114', '413111', '241112', '134111',
  '111242', '121142', '121241', '114212', '124112', '124211', '411212', '421112', '421211', '212141',
  '214121', '412121', '111143', '111341', '131141', '114113', '114311', '411113', '411311', '113141',
  '114131', '311141', '411131', '211412', '211214', '211232', '2331112',
] as const

const START_B = 104
const START_C = 105
const STOP = 106
export const QUIET_ZONE = 10

/** Texto admitido por el subconjunto B (ASCII imprimible); los demás caracteres se omiten. */
export function code128Text(value: string): string {
  return [...value.trim()].filter((char) => char >= ' ' && char <= '~').join('')
}

/** Valores de símbolo (inicio, datos y dígito de control, sin parada). Usa C para cadenas numéricas pares. */
export function code128Values(value: string): number[] {
  const text = code128Text(value)
  if (!text) return []
  const numeric = /^\d+$/.test(text) && text.length >= 4 && text.length % 2 === 0
  const data = numeric
    ? Array.from({ length: text.length / 2 }, (_, index) => Number(text.slice(index * 2, index * 2 + 2)))
    : [...text].map((char) => char.charCodeAt(0) - 32)
  const start = numeric ? START_C : START_B
  const checksum = data.reduce((sum, symbol, index) => sum + symbol * (index + 1), start) % 103
  return [start, ...data, checksum]
}

/** Anchos (en módulos) alternando barra y espacio, empezando por barra, incluida la parada. */
export function code128Widths(value: string): number[] {
  const values = code128Values(value)
  if (!values.length) return []
  return [...values, STOP].flatMap((symbol) => [...CODE128_PATTERNS[symbol]].map(Number))
}

/** Rectángulos de barras (x y ancho en módulos) con zona silenciosa a ambos lados. */
export function code128Bars(value: string): { bars: { x: number; width: number }[]; modules: number } {
  const widths = code128Widths(value)
  const bars: { x: number; width: number }[] = []
  let x = QUIET_ZONE
  widths.forEach((width, index) => {
    if (index % 2 === 0) bars.push({ x, width })
    x += width
  })
  return { bars, modules: widths.length ? x + QUIET_ZONE : 0 }
}
