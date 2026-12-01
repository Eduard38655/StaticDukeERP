export const PLATE_PREFIX_GROUPS = [
  {
    label: "Uso general y comercial",
    prefixes: [
      ["A", "Automóvil privado"], ["AA", "Automóvil privado"], ["G", "Jeepeta / SUV"],
      ["I", "Vehículo privado"], ["L", "Vehículo de carga"], ["K", "Motocicleta"],
      ["F", "Remolque"], ["U", "Vehículo pesado"], ["J", "Montacargas"], ["S", "Camión de volteo"],
    ],
  },
  {
    label: "Transporte público y turístico",
    prefixes: [
      ["B", "Transporte público interurbano"], ["D", "Autobús público urbano"],
      ["T", "Taxi urbano"], ["C", "Vehículo turístico"], ["P", "Taxi turístico"],
    ],
  },
  {
    label: "Oficiales, militares y policiales",
    prefixes: [
      ["OE", "Ejército"], ["OF", "Fuerza Aérea"], ["OM", "Armada"],
      ["OP", "Policía Nacional"], ["O", "Funcionarios del Estado"],
    ],
  },
  {
    label: "Exoneradas estatales",
    prefixes: [
      ["EA", "Automóvil estatal"], ["EG", "Jeep estatal"], ["EI", "Autobús estatal"],
      ["EL", "Carga estatal"], ["ED", "Ayuntamiento del Distrito Nacional"], ["EM", "Ayuntamientos municipales"],
    ],
  },
  {
    label: "Diplomáticas y organismos internacionales",
    prefixes: [["WD", "Diplomática"], ["VC", "Consular"], ["OI", "Organismo internacional"]],
  },
  {
    label: "Exoneraciones especiales y otras categorías",
    prefixes: [
      ["EX", "Exoneración especial"], ["YX", "Exoneración especial"], ["NZ", "Exoneración especial"],
      ["Z", "Exonerada de Orden Z"], ["DD", "Concesionario / dealer"], ["PP", "Provisional"],
      ["H", "Ambulancia"], ["M", "Carro fúnebre"],
    ],
  },
] as const;

export const COMMON_PLATE_PREFIXES = ["A", "AA", "G", "K", "L", "D", "DD", "I"] as const;

export interface PlateParts {
  prefix: string;
  digits: string;
}

const prefixesByLength = PLATE_PREFIX_GROUPS.flatMap((group) => group.prefixes.map(([prefix]) => prefix))
  .sort((left, right) => right.length - left.length);

/** El catálogo ayuda a capturar; los formatos desconocidos siguen admitiendo entrada libre. */
export function splitDominicanPlate(value: string): PlateParts | null {
  const normalized = value.trim().toUpperCase();
  if (/^\d*$/.test(normalized)) return { prefix: "", digits: normalized };
  for (const prefix of prefixesByLength) {
    if (!normalized.startsWith(prefix)) continue;
    const suffix = normalized.slice(prefix.length);
    if (/^[\s-]*\d*$/.test(suffix)) return { prefix, digits: suffix.replace(/^[\s-]*/, "") };
  }
  return null;
}

export function plateFromPaste(value: string, maxLength: number, currentPrefix = ""): string {
  const parts = splitDominicanPlate(value);
  if (!parts) return value.trim().toUpperCase().slice(0, maxLength);
  const prefix = parts.prefix || currentPrefix;
  return prefix + parts.digits.slice(0, Math.max(0, maxLength - prefix.length));
}

export function plateInputError(value: string, required: boolean, maxLength: number): string {
  if (value.length > maxLength) return `La placa admite hasta ${maxLength} caracteres.`;
  const parts = splitDominicanPlate(value);
  if (!required || !parts) return "";
  if (!parts.prefix) return "Selecciona el prefijo de la placa.";
  if (!parts.digits) return "Escribe los números de la placa.";
  return "";
}
