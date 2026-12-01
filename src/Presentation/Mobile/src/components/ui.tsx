import Feather from "@expo/vector-icons/Feather";
import { forwardRef, type ComponentProps, type ReactNode } from "react";
import {
  ActivityIndicator, Pressable, StyleSheet, Text, TextInput, View,
  type StyleProp, type TextInputProps, type ViewStyle,
} from "react-native";
import type { EstadoPrefactura } from "@/api/prefacturas";
import { ETIQUETAS_ESTADO } from "@/api/prefacturas";
import { colores, radio, sombra } from "@/tema";

export type NombreIcono = ComponentProps<typeof Feather>["name"];

// ==========================================
// BOTÓN
// ==========================================

type VarianteBoton = "primario" | "secundario" | "peligro" | "fantasma";

export function Boton({ titulo, onPress, variante = "primario", icono, cargando, deshabilitado, estilo, compacto }: {
  titulo: string;
  onPress: () => void;
  variante?: VarianteBoton;
  icono?: NombreIcono;
  cargando?: boolean;
  deshabilitado?: boolean;
  estilo?: StyleProp<ViewStyle>;
  compacto?: boolean;
}) {
  const inactivo = deshabilitado || cargando;
  const colorTexto = variante === "primario" || variante === "peligro" ? "#FFFFFF"
    : variante === "secundario" ? colores.primario : colores.textoSuave;
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityState={{ disabled: !!inactivo, busy: !!cargando }}
      disabled={inactivo}
      onPress={onPress}
      style={({ pressed }) => [
        estilos.boton,
        compacto && estilos.botonCompacto,
        estilos[`boton_${variante}`],
        pressed && !inactivo && { opacity: 0.85, transform: [{ scale: 0.98 }] },
        inactivo && { opacity: 0.55 },
        estilo,
      ]}
    >
      {cargando
        ? <ActivityIndicator color={colorTexto} />
        : <>
          {icono ? <Feather name={icono} size={compacto ? 16 : 18} color={colorTexto} /> : null}
          <Text style={[estilos.botonTexto, { color: colorTexto }, compacto && { fontSize: 14 }]}>{titulo}</Text>
        </>}
    </Pressable>
  );
}

export function BotonIcono({ icono, onPress, etiqueta, color = colores.textoSuave, deshabilitado }: {
  icono: NombreIcono;
  onPress: () => void;
  etiqueta: string;
  color?: string;
  deshabilitado?: boolean;
}) {
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityLabel={etiqueta}
      hitSlop={8}
      disabled={deshabilitado}
      onPress={onPress}
      style={({ pressed }) => [estilos.botonIcono, pressed && { backgroundColor: colores.primarioSuave }, deshabilitado && { opacity: 0.4 }]}
    >
      <Feather name={icono} size={20} color={color} />
    </Pressable>
  );
}

// ==========================================
// CAMPOS
// ==========================================

export function Etiqueta({ children }: { children: ReactNode }) {
  return <Text style={estilos.etiqueta}>{children}</Text>;
}

export const Campo = forwardRef<TextInput, TextInputProps & { etiqueta: string; estilo?: StyleProp<ViewStyle>; ayuda?: string }>(
  function Campo({ etiqueta, estilo, ayuda, editable = true, style, ...props }, ref) {
    return (
      <View style={estilo}>
        <Etiqueta>{etiqueta}</Etiqueta>
        <TextInput
          ref={ref}
          editable={editable}
          placeholderTextColor={colores.deshabilitado}
          style={[estilos.input, !editable && estilos.inputBloqueado, props.multiline && estilos.inputMultilinea, style]}
          {...props}
        />
        {ayuda ? <Text style={estilos.ayuda}>{ayuda}</Text> : null}
      </View>
    );
  },
);

// Campo de solo lectura que abre un selector (vehículo, empleados, fecha).
export function CampoSelector({ etiqueta, valor, placeholder, icono, onPress, deshabilitado, estilo, onLimpiar }: {
  etiqueta: string;
  valor: string;
  placeholder: string;
  icono: NombreIcono;
  onPress: () => void;
  deshabilitado?: boolean;
  estilo?: StyleProp<ViewStyle>;
  onLimpiar?: () => void;
}) {
  return (
    <View style={estilo}>
      <Etiqueta>{etiqueta}</Etiqueta>
      <Pressable
        accessibilityRole="button"
        accessibilityLabel={etiqueta}
        disabled={deshabilitado}
        onPress={onPress}
        style={({ pressed }) => [estilos.input, estilos.selector, deshabilitado && estilos.inputBloqueado, pressed && { borderColor: colores.primario }]}
      >
        <Feather name={icono} size={16} color={valor ? colores.primario : colores.deshabilitado} />
        <Text numberOfLines={1} style={[estilos.selectorTexto, !valor && { color: colores.deshabilitado }]}>{valor || placeholder}</Text>
        {valor && onLimpiar && !deshabilitado
          ? <Pressable hitSlop={10} onPress={onLimpiar} accessibilityLabel={`Quitar ${etiqueta}`}><Feather name="x" size={16} color={colores.textoSuave} /></Pressable>
          : <Feather name="chevron-down" size={16} color={colores.textoSuave} />}
      </Pressable>
    </View>
  );
}

// ==========================================
// CONTENEDORES Y AVISOS
// ==========================================

export function Tarjeta({ titulo, icono, children, estilo, accion }: {
  titulo?: string;
  icono?: NombreIcono;
  children: ReactNode;
  estilo?: StyleProp<ViewStyle>;
  accion?: ReactNode;
}) {
  return (
    <View style={[estilos.tarjeta, estilo]}>
      {titulo ? (
        <View style={estilos.tarjetaEncabezado}>
          {icono ? <View style={estilos.tarjetaIcono}><Feather name={icono} size={16} color={colores.primario} /></View> : null}
          <Text style={estilos.tarjetaTitulo}>{titulo}</Text>
          {accion ? <View style={{ marginLeft: "auto" }}>{accion}</View> : null}
        </View>
      ) : null}
      {children}
    </View>
  );
}

export function Aviso({ tipo, mensaje, onCerrar }: { tipo: "error" | "exito" | "info"; mensaje: string; onCerrar?: () => void }) {
  const paleta = tipo === "error" ? { fondo: colores.peligroSuave, texto: colores.peligro, icono: "alert-circle" as const }
    : tipo === "exito" ? { fondo: colores.exitoSuave, texto: colores.exito, icono: "check-circle" as const }
      : { fondo: colores.primarioSuave, texto: colores.primarioOscuro, icono: "info" as const };
  return (
    <View accessibilityRole="alert" style={[estilos.aviso, { backgroundColor: paleta.fondo }]}>
      <Feather name={paleta.icono} size={18} color={paleta.texto} style={{ marginTop: 1 }} />
      <Text style={[estilos.avisoTexto, { color: paleta.texto }]}>{mensaje}</Text>
      {onCerrar ? <Pressable hitSlop={10} onPress={onCerrar} accessibilityLabel="Cerrar aviso"><Feather name="x" size={18} color={paleta.texto} /></Pressable> : null}
    </View>
  );
}

const COLORES_ESTADO: Record<EstadoPrefactura, { fondo: string; texto: string }> = {
  open: { fondo: colores.primarioSuave, texto: colores.primario },
  closed: { fondo: colores.avisoSuave, texto: colores.aviso },
  invoiced: { fondo: colores.exitoSuave, texto: colores.exito },
  canceled: { fondo: colores.peligroSuave, texto: colores.peligro },
};

export function InsigniaEstado({ estado }: { estado: EstadoPrefactura }) {
  const paleta = COLORES_ESTADO[estado];
  return (
    <View style={[estilos.insignia, { backgroundColor: paleta.fondo }]}>
      <Text style={[estilos.insigniaTexto, { color: paleta.texto }]}>{ETIQUETAS_ESTADO[estado]}</Text>
    </View>
  );
}

export function Vacio({ icono, titulo, detalle }: { icono: NombreIcono; titulo: string; detalle?: string }) {
  return (
    <View style={estilos.vacio}>
      <Feather name={icono} size={30} color={colores.primarioBorde} />
      <Text style={estilos.vacioTitulo}>{titulo}</Text>
      {detalle ? <Text style={estilos.vacioDetalle}>{detalle}</Text> : null}
    </View>
  );
}

export const estilos = StyleSheet.create({
  boton: {
    minHeight: 50, borderRadius: radio.md, paddingHorizontal: 18,
    flexDirection: "row", alignItems: "center", justifyContent: "center", gap: 8,
  },
  botonCompacto: { minHeight: 40, paddingHorizontal: 12 },
  boton_primario: { backgroundColor: colores.primario },
  boton_secundario: { backgroundColor: colores.tarjeta, borderWidth: 1, borderColor: colores.primarioBorde },
  boton_peligro: { backgroundColor: colores.peligro },
  boton_fantasma: { backgroundColor: "transparent" },
  botonTexto: { fontSize: 16, fontWeight: "700" },
  botonIcono: { width: 40, height: 40, borderRadius: 20, alignItems: "center", justifyContent: "center" },
  etiqueta: {
    fontSize: 11, fontWeight: "700", letterSpacing: 0.8, textTransform: "uppercase",
    color: colores.textoSuave, marginBottom: 6,
  },
  input: {
    minHeight: 48, borderRadius: radio.md, borderWidth: 1, borderColor: colores.borde,
    backgroundColor: colores.tarjeta, paddingHorizontal: 14, fontSize: 16, color: colores.texto,
  },
  inputBloqueado: { backgroundColor: "#F0F1F6", color: colores.textoSuave },
  inputMultilinea: { minHeight: 84, paddingTop: 12, textAlignVertical: "top" },
  ayuda: { fontSize: 12, color: colores.textoSuave, marginTop: 4 },
  selector: { flexDirection: "row", alignItems: "center", gap: 10 },
  selectorTexto: { flex: 1, fontSize: 16, color: colores.texto },
  tarjeta: { backgroundColor: colores.tarjeta, borderRadius: radio.lg, padding: 16, gap: 14, ...sombra },
  tarjetaEncabezado: { flexDirection: "row", alignItems: "center", gap: 10 },
  tarjetaIcono: {
    width: 30, height: 30, borderRadius: 10, backgroundColor: colores.primarioSuave,
    alignItems: "center", justifyContent: "center",
  },
  tarjetaTitulo: { fontSize: 16, fontWeight: "700", color: colores.texto },
  aviso: { flexDirection: "row", gap: 10, borderRadius: radio.md, padding: 12, alignItems: "flex-start" },
  avisoTexto: { flex: 1, fontSize: 14, lineHeight: 20, fontWeight: "500" },
  insignia: { borderRadius: 999, paddingHorizontal: 10, paddingVertical: 4, alignSelf: "flex-start" },
  insigniaTexto: { fontSize: 12, fontWeight: "700" },
  vacio: { alignItems: "center", paddingVertical: 36, paddingHorizontal: 24, gap: 8 },
  vacioTitulo: { fontSize: 16, fontWeight: "600", color: colores.texto, textAlign: "center" },
  vacioDetalle: { fontSize: 14, color: colores.textoSuave, textAlign: "center", lineHeight: 20 },
});
