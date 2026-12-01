import { Pressable, StyleSheet, Text, View } from "react-native";
import { colores, radio } from "@/tema";
import { Etiqueta } from "./ui";

/** Lista corta de opciones fijas (como un combo del legacy) mostrada como fichas táctiles. */
export function SelectorOpciones({ etiqueta, opciones, valor, onCambiar, deshabilitado }: {
  etiqueta: string;
  opciones: { codigo: number; etiqueta: string }[];
  valor: number;
  onCambiar: (codigo: number) => void;
  deshabilitado?: boolean;
}) {
  return (
    <View>
      <Etiqueta>{etiqueta}</Etiqueta>
      <View style={estilos.fila} accessibilityRole="radiogroup" accessibilityLabel={etiqueta}>
        {opciones.map((opcion) => {
          const activa = opcion.codigo === valor;
          return (
            <Pressable
              key={opcion.codigo}
              accessibilityRole="radio"
              accessibilityState={{ selected: activa, disabled: deshabilitado }}
              disabled={deshabilitado}
              onPress={() => onCambiar(opcion.codigo)}
              style={({ pressed }) => [estilos.ficha, activa && estilos.fichaActiva, deshabilitado && estilos.fichaBloqueada, pressed && !activa && { borderColor: colores.primario }]}
            >
              <Text style={[estilos.texto, activa && estilos.textoActivo]}>{opcion.etiqueta}</Text>
            </Pressable>
          );
        })}
      </View>
    </View>
  );
}

const estilos = StyleSheet.create({
  fila: { flexDirection: "row", flexWrap: "wrap", gap: 8 },
  ficha: {
    minHeight: 40,
    paddingHorizontal: 14,
    justifyContent: "center",
    borderRadius: radio.md,
    borderWidth: 1,
    borderColor: colores.borde,
    backgroundColor: colores.tarjeta,
  },
  fichaActiva: { borderColor: colores.primario, backgroundColor: colores.primarioSuave },
  fichaBloqueada: { opacity: 0.6 },
  texto: { fontSize: 14, color: colores.texto, fontVariant: ["tabular-nums"] },
  textoActivo: { color: colores.primario, fontWeight: "600" },
});
