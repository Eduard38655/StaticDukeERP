import Feather from "@expo/vector-icons/Feather";
import { useEffect, useRef, useState, type ReactNode } from "react";
import { ActivityIndicator, FlatList, Modal, Pressable, StyleSheet, Text, TextInput, View } from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import { esCancelacion, mensajeError } from "@/lib/http";
import { colores, radio } from "@/tema";
import { Aviso, BotonIcono, Vacio } from "./ui";

// Selector de pantalla completa con búsqueda remota (reemplaza al SearchableSelect de Web).
export function ModalBusqueda<T>({ visible, titulo, placeholder, buscar, claveItem, renderItem, onSeleccionar, onCerrar, mayusculas = false, pie }: {
  visible: boolean;
  titulo: string;
  placeholder: string;
  buscar: (texto: string, signal: AbortSignal) => Promise<T[]>;
  claveItem: (item: T) => string;
  renderItem: (item: T) => ReactNode;
  onSeleccionar: (item: T) => void;
  onCerrar: () => void;
  mayusculas?: boolean;
  pie?: ReactNode;
}) {
  const [texto, setTexto] = useState("");
  const [items, setItems] = useState<T[]>([]);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const buscarRef = useRef(buscar);
  buscarRef.current = buscar;

  useEffect(() => {
    if (!visible) return;
    const controlador = new AbortController();
    setCargando(true);
    setError(null);
    const espera = setTimeout(() => {
      buscarRef.current(texto, controlador.signal)
        .then((resultado) => { setItems(resultado); setCargando(false); })
        .catch((razon: unknown) => {
          if (esCancelacion(razon)) return;
          setError(mensajeError(razon, "No se pudo completar la búsqueda."));
          setCargando(false);
        });
    }, texto ? 300 : 0);
    return () => { clearTimeout(espera); controlador.abort(); };
  }, [texto, visible]);

  useEffect(() => { if (!visible) { setTexto(""); setItems([]); } }, [visible]);

  return (
    <Modal visible={visible} animationType="slide" presentationStyle="pageSheet" onRequestClose={onCerrar}>
      <SafeAreaView style={estilos.contenedor} edges={["top", "bottom"]}>
        <View style={estilos.encabezado}>
          <Text style={estilos.titulo}>{titulo}</Text>
          <BotonIcono icono="x" etiqueta="Cerrar" onPress={onCerrar} />
        </View>
        <View style={estilos.buscador}>
          <Feather name="search" size={18} color={colores.textoSuave} />
          <TextInput
            autoFocus
            value={texto}
            onChangeText={setTexto}
            placeholder={placeholder}
            placeholderTextColor={colores.deshabilitado}
            autoCapitalize={mayusculas ? "characters" : "none"}
            autoCorrect={false}
            returnKeyType="search"
            style={estilos.buscadorInput}
          />
          {cargando ? <ActivityIndicator color={colores.primario} /> : texto
            ? <Pressable hitSlop={10} onPress={() => setTexto("")} accessibilityLabel="Limpiar búsqueda"><Feather name="x-circle" size={18} color={colores.textoSuave} /></Pressable>
            : null}
        </View>
        {error ? <View style={{ paddingHorizontal: 16, paddingBottom: 8 }}><Aviso tipo="error" mensaje={error} /></View> : null}
        <FlatList
          data={items}
          keyExtractor={claveItem}
          keyboardShouldPersistTaps="handled"
          keyboardDismissMode="on-drag"
          contentContainerStyle={{ paddingHorizontal: 16, paddingBottom: 24 }}
          ItemSeparatorComponent={() => <View style={{ height: 8 }} />}
          ListEmptyComponent={cargando || error ? null : <Vacio icono="search" titulo="Sin resultados" detalle={texto ? "Prueba con otro texto." : undefined} />}
          renderItem={({ item }) => (
            <Pressable
              accessibilityRole="button"
              onPress={() => onSeleccionar(item)}
              style={({ pressed }) => [estilos.item, pressed && { borderColor: colores.primario, backgroundColor: colores.primarioSuave }]}
            >
              {renderItem(item)}
            </Pressable>
          )}
        />
        {pie}
      </SafeAreaView>
    </Modal>
  );
}

const estilos = StyleSheet.create({
  contenedor: { flex: 1, backgroundColor: colores.fondo },
  encabezado: { flexDirection: "row", alignItems: "center", justifyContent: "space-between", paddingHorizontal: 16, paddingTop: 8, paddingBottom: 4 },
  titulo: { fontSize: 20, fontWeight: "800", color: colores.texto },
  buscador: {
    flexDirection: "row", alignItems: "center", gap: 10, margin: 16, marginTop: 8, paddingHorizontal: 14,
    minHeight: 50, borderRadius: radio.md, borderWidth: 1, borderColor: colores.primarioBorde, backgroundColor: colores.tarjeta,
  },
  buscadorInput: { flex: 1, fontSize: 16, color: colores.texto, paddingVertical: 10 },
  item: { backgroundColor: colores.tarjeta, borderRadius: radio.md, borderWidth: 1, borderColor: colores.borde, padding: 14 },
});
