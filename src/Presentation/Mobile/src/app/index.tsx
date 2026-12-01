import Feather from "@expo/vector-icons/Feather";
import { router, Stack, useFocusEffect } from "expo-router";
import { useCallback, useEffect, useRef, useState } from "react";
import { ActivityIndicator, Alert, FlatList, Pressable, RefreshControl, StyleSheet, Text, TextInput, View } from "react-native";
import { useSafeAreaInsets } from "react-native-safe-area-context";
import { obtenerPrefacturas, type ResumenPrefactura } from "@/api/prefacturas";
import { Aviso, BotonIcono, InsigniaEstado, Vacio } from "@/components/ui";
import { dinero, fechaCorta } from "@/lib/formato";
import { esCancelacion, mensajeError } from "@/lib/http";
import { useSesion } from "@/sesion/SesionContext";
import { colores, radio, sombra } from "@/tema";

const TAMANO_PAGINA = 20;

const abrir = (numero: number | "nueva") =>
  router.push({ pathname: "/prefactura/[numero]", params: { numero: String(numero) } });

export default function ListaPrefacturas() {
  const { sesion, salir } = useSesion();
  const insets = useSafeAreaInsets();
  const [busqueda, setBusqueda] = useState("");
  const [items, setItems] = useState<ResumenPrefactura[]>([]);
  const [pagina, setPagina] = useState(1);
  const [totalPaginas, setTotalPaginas] = useState(1);
  const [totalItems, setTotalItems] = useState(0);
  const [cargando, setCargando] = useState(true);
  const [refrescando, setRefrescando] = useState(false);
  const [cargandoMas, setCargandoMas] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const controlador = useRef<AbortController | null>(null);
  const busquedaRef = useRef(busqueda);
  busquedaRef.current = busqueda;

  const cargar = useCallback(async (page: number, modo: "inicial" | "refresco" | "mas") => {
    controlador.current?.abort();
    const actual = new AbortController();
    controlador.current = actual;
    if (modo === "inicial") setCargando(true);
    if (modo === "refresco") setRefrescando(true);
    if (modo === "mas") setCargandoMas(true);
    try {
      const respuesta = await obtenerPrefacturas(busquedaRef.current.trim(), page, TAMANO_PAGINA, actual.signal);
      setItems((previos) => page === 1 ? respuesta.items : [
        ...previos,
        ...respuesta.items.filter((item) => !previos.some((previo) => previo.number === item.number)),
      ]);
      setPagina(respuesta.page);
      setTotalPaginas(respuesta.totalPages);
      setTotalItems(respuesta.totalItems);
      setError(null);
    } catch (razon) {
      if (!esCancelacion(razon)) setError(mensajeError(razon, "No se pudieron cargar las pre-facturas."));
    } finally {
      if (controlador.current === actual) {
        setCargando(false);
        setRefrescando(false);
        setCargandoMas(false);
      }
    }
  }, []);

  // Búsqueda con espera corta mientras se escribe.
  useEffect(() => {
    const espera = setTimeout(() => void cargar(1, "inicial"), busqueda ? 350 : 0);
    return () => clearTimeout(espera);
  }, [busqueda, cargar]);

  // Al volver de una pre-factura se refresca la primera página sin borrar la lista.
  const primeraVez = useRef(true);
  useFocusEffect(useCallback(() => {
    if (primeraVez.current) { primeraVez.current = false; return; }
    void cargar(1, "refresco");
  }, [cargar]));

  useEffect(() => () => controlador.current?.abort(), []);

  const confirmarSalida = () => Alert.alert("Cerrar sesión", "¿Deseas salir de DukeERP?", [
    { text: "Cancelar", style: "cancel" },
    { text: "Salir", style: "destructive", onPress: () => void salir() },
  ]);

  const abrirPorNumero = () => {
    const texto = busqueda.trim();
    if (/^\d+$/.test(texto)) abrir(Number(texto));
  };

  return (
    <View style={{ flex: 1 }}>
      <Stack.Screen options={{
        headerRight: () => <BotonIcono icono="log-out" etiqueta="Cerrar sesión" onPress={confirmarSalida} />,
      }} />
      <FlatList
        data={items}
        keyExtractor={(item) => String(item.number)}
        contentContainerStyle={{ padding: 16, paddingBottom: 110 + insets.bottom, gap: 10 }}
        keyboardShouldPersistTaps="handled"
        keyboardDismissMode="on-drag"
        refreshControl={<RefreshControl refreshing={refrescando} onRefresh={() => void cargar(1, "refresco")} colors={[colores.primario]} tintColor={colores.primario} />}
        onEndReachedThreshold={0.4}
        onEndReached={() => { if (!cargando && !cargandoMas && pagina < totalPaginas) void cargar(pagina + 1, "mas"); }}
        ListHeaderComponent={
          <View style={{ gap: 12, marginBottom: 2 }}>
            <View>
              <Text style={estilos.saludo}>Hola, {sesion?.displayName.trim() || sesion?.username}</Text>
              <Text style={estilos.resumen}>{cargando ? "Cargando…" : `${totalItems} pre-factura${totalItems === 1 ? "" : "s"}`}</Text>
            </View>
            <View style={estilos.buscador}>
              <Feather name="search" size={18} color={colores.textoSuave} />
              <TextInput
                value={busqueda}
                onChangeText={setBusqueda}
                placeholder="Número, placa o cliente"
                placeholderTextColor={colores.deshabilitado}
                autoCapitalize="characters"
                autoCorrect={false}
                returnKeyType="search"
                onSubmitEditing={abrirPorNumero}
                style={estilos.buscadorInput}
              />
              {busqueda ? <Pressable hitSlop={10} onPress={() => setBusqueda("")} accessibilityLabel="Limpiar búsqueda"><Feather name="x-circle" size={18} color={colores.textoSuave} /></Pressable> : null}
            </View>
            {error ? <Aviso tipo="error" mensaje={error} onCerrar={() => setError(null)} /> : null}
          </View>
        }
        ListEmptyComponent={cargando
          ? <ActivityIndicator style={{ marginTop: 40 }} color={colores.primario} size="large" />
          : error ? null : <Vacio icono="file-text" titulo={busqueda ? "No hay pre-facturas que coincidan" : "Aún no hay pre-facturas"} detalle="Toca “Nueva” para registrar el servicio de un vehículo." />}
        ListFooterComponent={cargandoMas ? <ActivityIndicator style={{ marginVertical: 16 }} color={colores.primario} /> : null}
        renderItem={({ item }) => (
          <Pressable
            accessibilityRole="button"
            accessibilityLabel={`Pre-factura ${item.number}, ${item.plate}`}
            onPress={() => abrir(item.number)}
            style={({ pressed }) => [estilos.item, pressed && { transform: [{ scale: 0.99 }], opacity: 0.9 }]}
          >
            <View style={estilos.itemFila}>
              <Text style={estilos.numero}>#{item.number}</Text>
              <InsigniaEstado estado={item.status} />
            </View>
            <View style={estilos.itemFila}>
              <View style={{ flex: 1, gap: 2 }}>
                <Text style={estilos.placa}>{item.plate.trim() || "Sin placa"}</Text>
                <Text style={estilos.cliente} numberOfLines={1}>{item.clientName.trim()}</Text>
              </View>
              <View style={{ alignItems: "flex-end", gap: 2 }}>
                <Text style={estilos.total}>{dinero(item.total)}</Text>
                <Text style={estilos.fecha}>{fechaCorta(item.date)}{item.invoiceNumber ? ` · Fact. ${item.invoiceNumber}` : ""}</Text>
              </View>
            </View>
          </Pressable>
        )}
      />
      <Pressable
        accessibilityRole="button"
        accessibilityLabel="Nueva pre-factura"
        onPress={() => abrir("nueva")}
        style={({ pressed }) => [estilos.fab, { bottom: 20 + insets.bottom }, pressed && { transform: [{ scale: 0.96 }] }]}
      >
        <Feather name="plus" size={22} color="#FFFFFF" />
        <Text style={estilos.fabTexto}>Nueva</Text>
      </Pressable>
    </View>
  );
}

const estilos = StyleSheet.create({
  saludo: { fontSize: 22, fontWeight: "800", color: colores.texto },
  resumen: { fontSize: 14, color: colores.textoSuave, marginTop: 2 },
  buscador: {
    flexDirection: "row", alignItems: "center", gap: 10, paddingHorizontal: 14, minHeight: 50,
    borderRadius: radio.md, borderWidth: 1, borderColor: colores.borde, backgroundColor: colores.tarjeta,
  },
  buscadorInput: { flex: 1, fontSize: 16, color: colores.texto, paddingVertical: 10 },
  item: { backgroundColor: colores.tarjeta, borderRadius: radio.lg, padding: 14, gap: 10, ...sombra },
  itemFila: { flexDirection: "row", alignItems: "center", justifyContent: "space-between", gap: 12 },
  numero: { fontSize: 13, fontWeight: "700", color: colores.textoSuave, letterSpacing: 0.4 },
  placa: { fontSize: 18, fontWeight: "800", color: colores.texto, fontVariant: ["tabular-nums"], letterSpacing: 0.5 },
  cliente: { fontSize: 14, color: colores.textoSuave },
  total: { fontSize: 16, fontWeight: "800", color: colores.texto },
  fecha: { fontSize: 12, color: colores.textoSuave },
  fab: {
    position: "absolute", right: 20, height: 56, paddingHorizontal: 22, borderRadius: 28,
    backgroundColor: colores.primario, flexDirection: "row", alignItems: "center", gap: 8,
    shadowColor: colores.primario, shadowOpacity: 0.35, shadowRadius: 12, shadowOffset: { width: 0, height: 6 }, elevation: 6,
  },
  fabTexto: { color: "#FFFFFF", fontSize: 16, fontWeight: "700" },
});
