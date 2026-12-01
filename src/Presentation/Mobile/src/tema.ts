// Paleta alineada con Web (src/index.css: --color-primary #5b5ce2).
export const colores = {
  primario: "#5B5CE2",
  primarioOscuro: "#4344C4",
  primarioSuave: "#F1F1FF",
  primarioBorde: "#CDD4FF",
  fondo: "#F5F6FA",
  tarjeta: "#FFFFFF",
  texto: "#14152B",
  textoSuave: "#6B6F86",
  borde: "#E3E5EE",
  peligro: "#D93A4A",
  peligroSuave: "#FDECEE",
  exito: "#12805C",
  exitoSuave: "#E6F6EF",
  aviso: "#A86200",
  avisoSuave: "#FFF4E0",
  deshabilitado: "#B9BBD0",
} as const;

export const radio = { sm: 8, md: 12, lg: 16, xl: 20 } as const;

export const sombra = {
  shadowColor: "#1B1D4A",
  shadowOpacity: 0.06,
  shadowRadius: 10,
  shadowOffset: { width: 0, height: 3 },
  elevation: 2,
} as const;
