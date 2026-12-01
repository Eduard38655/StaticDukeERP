import Feather from "@expo/vector-icons/Feather";
import { useEffect, useState } from "react";
import { Pressable, StyleSheet, Text, TextInput, View } from "react-native";
import { calcularLinea } from "@/lib/calculos";
import { dinero, leerNumero, numero } from "@/lib/formato";
import { colores, radio } from "@/tema";

export interface LineaBorrador {
  productId: number;
  description: string;
  unit: string;
  stock: number;
  taxable: boolean;
  quantity: number;
  unitPrice: number;
  discountPercent: number;
}

// Campo numérico que solo confirma el valor al salir, para no pelear con lo que se escribe.
function CampoNumero({ etiqueta, valor, onConfirmar, editable, vacioEnCero }: {
  etiqueta?: string;
  valor: number;
  onConfirmar: (valor: number) => boolean;
  editable: boolean;
  vacioEnCero?: boolean;
}) {
  const formatear = (actual: number) => vacioEnCero && actual === 0 ? "" : String(actual);
  const [texto, setTexto] = useState(formatear(valor));
  useEffect(() => setTexto(formatear(valor)), [valor]);
  const confirmar = () => {
    const leido = vacioEnCero && texto.trim() === "" ? 0 : leerNumero(texto);
    if (!Number.isFinite(leido) || !onConfirmar(leido)) setTexto(formatear(valor));
  };
  return (
    <View style={{ flex: 1, minWidth: 0 }}>
      {etiqueta ? <Text style={estilos.mini}>{etiqueta}</Text> : null}
      <TextInput
        value={texto}
        editable={editable}
        onChangeText={setTexto}
        onEndEditing={confirmar}
        keyboardType="decimal-pad"
        selectTextOnFocus
        placeholder={vacioEnCero ? "0" : undefined}
        placeholderTextColor={colores.deshabilitado}
        accessibilityLabel={etiqueta}
        style={[estilos.input, !editable && estilos.bloqueado]}
      />
    </View>
  );
}

function BotonPaso({ icono, etiqueta, onPress, deshabilitado }: {
  icono: "minus" | "plus";
  etiqueta: string;
  onPress: () => void;
  deshabilitado?: boolean;
}) {
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={etiqueta}
      disabled={deshabilitado}
      onPress={onPress}
      hitSlop={4}
      style={({ pressed }) => [estilos.paso, pressed && { backgroundColor: colores.primarioBorde }, deshabilitado && { opacity: 0.35 }]}
    >
      <Feather name={icono} size={16} color={colores.primario} />
    </Pressable>
  );
}

// Tarjeta compacta: se muestran dos por fila en celular y tablet.
export function LineaEditable({ linea, indice, editable, onCambiar, onQuitar }: {
  linea: LineaBorrador;
  indice: number;
  editable: boolean;
  onCambiar: (cambios: Partial<LineaBorrador>) => string | null;
  onQuitar: () => void;
}) {
  const totales = calcularLinea(linea);
  const aplicar = (cambios: Partial<LineaBorrador>) => onCambiar(cambios) === null;
  const sinExistencia = editable && linea.stock < linea.quantity;

  return (
    <View style={estilos.contenedor}>
      <View style={estilos.encabezado}>
        <Text style={estilos.descripcion} numberOfLines={2}>{linea.description}</Text>
        {editable ? (
          <Pressable hitSlop={8} onPress={onQuitar} accessibilityRole="button" accessibilityLabel={`Quitar ${linea.description}`} style={estilos.quitar}>
            <Feather name="trash-2" size={16} color={colores.peligro} />
          </Pressable>
        ) : null}
      </View>
      <Text style={estilos.meta} numberOfLines={1}>
        #{indice + 1} · Cód. {linea.productId}{linea.taxable ? " · ITBIS" : " · Exento"}
      </Text>

      <View>
        <Text style={estilos.mini}>Cantidad{linea.unit ? ` (${linea.unit})` : ""}</Text>
        <View style={estilos.cantidad}>
          {editable ? <BotonPaso icono="minus" etiqueta="Restar uno" deshabilitado={linea.quantity <= 1}
            onPress={() => aplicar({ quantity: Math.max(1, linea.quantity - 1) })} /> : null}
          <CampoNumero valor={linea.quantity} editable={editable} onConfirmar={(valor) => valor > 0 && aplicar({ quantity: valor })} />
          {editable ? <BotonPaso icono="plus" etiqueta="Sumar uno"
            onPress={() => aplicar({ quantity: linea.quantity + 1 })} /> : null}
        </View>
      </View>
      <CampoNumero etiqueta="Precio" valor={linea.unitPrice} editable={editable}
        onConfirmar={(valor) => valor >= 0 && aplicar({ unitPrice: valor })} />
      <CampoNumero etiqueta="Desc. %" valor={linea.discountPercent} editable={editable} vacioEnCero
        onConfirmar={(valor) => valor >= 0 && valor <= 100 && aplicar({ discountPercent: valor })} />

      <View style={estilos.pie}>
        {editable ? <Text style={[estilos.meta, sinExistencia && { color: colores.peligro, fontWeight: "700" }]}>Disp. {numero(linea.stock)}</Text> : <View />}
        <Text style={estilos.importe} numberOfLines={1} adjustsFontSizeToFit>{dinero(totales.total)}</Text>
      </View>
    </View>
  );
}

const estilos = StyleSheet.create({
  contenedor: {
    borderWidth: 1, borderColor: colores.borde, borderRadius: radio.md, padding: 10, gap: 8,
    backgroundColor: colores.tarjeta,
  },
  encabezado: { flexDirection: "row", gap: 6, alignItems: "flex-start" },
  descripcion: { flex: 1, fontSize: 14, fontWeight: "700", color: colores.texto, minHeight: 36 },
  quitar: { width: 28, height: 28, borderRadius: 14, alignItems: "center", justifyContent: "center", backgroundColor: colores.peligroSuave },
  meta: { fontSize: 11, color: colores.textoSuave },
  mini: { fontSize: 10, fontWeight: "700", letterSpacing: 0.5, textTransform: "uppercase", color: colores.textoSuave, marginBottom: 3 },
  cantidad: { flexDirection: "row", alignItems: "center", gap: 4 },
  paso: { width: 32, height: 38, borderRadius: radio.sm, backgroundColor: colores.primarioSuave, alignItems: "center", justifyContent: "center" },
  input: {
    minHeight: 38, borderRadius: radio.sm, borderWidth: 1, borderColor: colores.borde, paddingHorizontal: 6,
    fontSize: 15, color: colores.texto, textAlign: "center", backgroundColor: colores.tarjeta,
  },
  bloqueado: { backgroundColor: "#F0F1F6", color: colores.textoSuave },
  pie: { flexDirection: "row", justifyContent: "space-between", alignItems: "center", gap: 6, borderTopWidth: 1, borderTopColor: colores.borde, paddingTop: 8 },
  importe: { flexShrink: 1, fontSize: 15, fontWeight: "800", color: colores.texto },
});
