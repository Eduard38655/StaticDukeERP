import Feather from "@expo/vector-icons/Feather";
import { useEffect, useRef, useState } from "react";
import { ActivityIndicator, Platform, Pressable, StyleSheet, Text, TextInput, View } from "react-native";
import { buscarProductos, obtenerProducto, precioSugerido, type Producto } from "@/api/catalogos";
import { dinero, leerNumero, numero } from "@/lib/formato";
import { ErrorApi, esCancelacion, mensajeError } from "@/lib/http";
import { colores, radio } from "@/tema";

// Fila de captura rápida, igual que QuickAddLine de Web: código + Enter, o búsqueda por
// descripción; luego cantidad y precio, y Enter o ✓ agrega la línea.
export function AgregarProducto({ onAgregar, deshabilitado }: {
  onAgregar: (producto: Producto, cantidad: number, precio: number) => string | null;
  deshabilitado?: boolean;
}) {
  const codigoRef = useRef<TextInput>(null);
  const cantidadRef = useRef<TextInput>(null);
  const [codigo, setCodigo] = useState("");
  const [busqueda, setBusqueda] = useState("");
  const [resultados, setResultados] = useState<Producto[]>([]);
  const [buscando, setBuscando] = useState(false);
  const [producto, setProducto] = useState<Producto | null>(null);
  const [cantidad, setCantidad] = useState("1");
  const [precio, setPrecio] = useState("");
  const [resolviendo, setResolviendo] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const aplicar = (encontrado: Producto) => {
    setProducto(encontrado);
    setCodigo(String(encontrado.codPro));
    setCantidad("1");
    setPrecio(String(precioSugerido(encontrado)));
    setBusqueda("");
    setResultados([]);
    setError(null);
  };

  const limpiar = () => {
    setProducto(null);
    setCodigo("");
    setCantidad("1");
    setPrecio("");
    setBusqueda("");
    setResultados([]);
  };

  // Búsqueda por descripción con espera corta mientras se escribe.
  useEffect(() => {
    const texto = busqueda.trim();
    if (texto.length < 2) { setResultados([]); setBuscando(false); return; }
    const controlador = new AbortController();
    setBuscando(true);
    const espera = setTimeout(() => {
      buscarProductos(texto, controlador.signal)
        .then((items) => { setResultados(items.slice(0, 8)); setBuscando(false); })
        .catch((razon: unknown) => {
          if (esCancelacion(razon)) return;
          setError(mensajeError(razon, "No se pudo buscar el producto."));
          setBuscando(false);
        });
    }, 300);
    return () => { clearTimeout(espera); controlador.abort(); };
  }, [busqueda]);

  const resolverCodigo = async (crudo: string) => {
    const texto = crudo.trim();
    if (!texto) return;
    const code = Number(texto);
    if (!Number.isInteger(code) || code <= 0) { setError("Escribe un código válido."); return; }
    setResolviendo(true);
    setError(null);
    try {
      const encontrado = await obtenerProducto(code);
      if (encontrado.nulo !== 0) { setProducto(null); setError(`El producto ${code} no está activo.`); return; }
      aplicar(encontrado);
      setTimeout(() => cantidadRef.current?.focus(), 50);
    } catch (razon) {
      setProducto(null);
      setError(razon instanceof ErrorApi && razon.status === 404
        ? `No se encontró el producto ${code}.`
        : mensajeError(razon, "No se pudo consultar el producto."));
    } finally {
      setResolviendo(false);
    }
  };

  const confirmar = () => {
    if (!producto) return;
    const valorCantidad = leerNumero(cantidad);
    const valorPrecio = leerNumero(precio);
    if (!(valorCantidad > 0)) { setError("La cantidad debe ser mayor a cero."); return; }
    if (!Number.isFinite(valorPrecio) || valorPrecio < 0) { setError("El precio no puede ser negativo."); return; }
    const errorAgregar = onAgregar(producto, valorCantidad, valorPrecio);
    if (errorAgregar) { setError(errorAgregar); return; }
    setError(null);
    limpiar();
    codigoRef.current?.focus();
  };

  const alEnviarCodigo = () => {
    if (producto && String(producto.codPro) === codigo.trim()) confirmar();
    else void resolverCodigo(codigo);
  };

  const alSalirCodigo = () => {
    if (!codigo.trim()) return;
    if (producto && String(producto.codPro) === codigo.trim()) return;
    void resolverCodigo(codigo);
  };

  return (
    <View style={estilos.contenedor}>
      <View style={estilos.fila}>
        <View style={{ width: "34%" }}>
          <TextInput
            ref={codigoRef}
            value={codigo}
            onChangeText={(texto) => {
              setCodigo(texto.replace(/\D/g, "").replace(/^0+/, ""));
              if (producto) setProducto(null);
            }}
            onSubmitEditing={alEnviarCodigo}
            onBlur={alSalirCodigo}
            submitBehavior="submit"
            returnKeyType="next"
            // El teclado numérico de iOS no tiene Enter; este sí, para confirmar el código.
            keyboardType={Platform.OS === "ios" ? "numbers-and-punctuation" : "number-pad"}
            placeholder="Código"
            placeholderTextColor={colores.deshabilitado}
            editable={!deshabilitado}
            accessibilityLabel="Código del producto"
            style={[estilos.input, estilos.codigo]}
          />
        </View>
        <View style={[estilos.input, estilos.buscador]}>
          <Feather name="search" size={16} color={colores.textoSuave} />
          <TextInput
            value={busqueda}
            onChangeText={setBusqueda}
            placeholder="Buscar por descripción"
            placeholderTextColor={colores.deshabilitado}
            autoCorrect={false}
            editable={!deshabilitado}
            accessibilityLabel="Buscar producto por descripción"
            style={estilos.buscadorInput}
          />
          {buscando || resolviendo ? <ActivityIndicator size="small" color={colores.primario} /> : busqueda
            ? <Pressable hitSlop={10} onPress={() => setBusqueda("")} accessibilityLabel="Limpiar búsqueda"><Feather name="x" size={16} color={colores.textoSuave} /></Pressable>
            : null}
        </View>
      </View>

      {resultados.length > 0 ? (
        <View style={estilos.resultados}>
          {resultados.map((item, indice) => (
            <Pressable
              key={item.codPro}
              accessibilityRole="button"
              onPress={() => { aplicar(item); setTimeout(() => cantidadRef.current?.focus(), 50); }}
              style={({ pressed }) => [estilos.resultado, indice > 0 && estilos.resultadoBorde, pressed && { backgroundColor: colores.primarioSuave }]}
            >
              <View style={{ flex: 1 }}>
                <Text style={estilos.resultadoTitulo} numberOfLines={1}>{item.desPro.trim()}</Text>
                <Text style={[estilos.meta, item.exiPro <= 0 && { color: colores.peligro }]} numberOfLines={1}>
                  #{item.codPro} · {item.exiPro > 0 ? `Disp. ${numero(item.exiPro)} ${item.abrUni.trim()}` : "Sin disponibilidad"}
                </Text>
              </View>
              <Text style={estilos.resultadoPrecio}>{dinero(precioSugerido(item))}</Text>
            </Pressable>
          ))}
        </View>
      ) : null}

      <View style={[estilos.descripcion, !producto && { opacity: 0.6 }]}>
        <Text style={producto ? estilos.descripcionTexto : estilos.descripcionVacia} numberOfLines={2}>
          {producto ? producto.desPro.trim() : "Descripción"}
        </Text>
        {producto ? (
          <Text style={[estilos.meta, producto.exiPro <= 0 && { color: colores.peligro, fontWeight: "600" }]}>
            {producto.abrUni.trim() || "—"} · Disp. {numero(producto.exiPro)} · {producto.itbPro === 1 ? "ITBIS incluido" : "Exento"}
          </Text>
        ) : null}
      </View>

      <View style={estilos.fila}>
        <View style={{ flex: 1 }}>
          <Text style={estilos.mini}>Cantidad</Text>
          <TextInput
            ref={cantidadRef}
            value={cantidad}
            onChangeText={setCantidad}
            onSubmitEditing={confirmar}
            submitBehavior="submit"
            returnKeyType="done"
            keyboardType="decimal-pad"
            selectTextOnFocus
            editable={!!producto && !deshabilitado}
            accessibilityLabel="Cantidad"
            style={[estilos.input, !producto && estilos.bloqueado]}
          />
        </View>
        <View style={{ flex: 1.3 }}>
          <Text style={estilos.mini}>Precio</Text>
          <TextInput
            value={precio}
            onChangeText={setPrecio}
            onSubmitEditing={confirmar}
            submitBehavior="submit"
            returnKeyType="done"
            keyboardType="decimal-pad"
            selectTextOnFocus
            editable={!!producto && !deshabilitado}
            accessibilityLabel="Precio"
            style={[estilos.input, !producto && estilos.bloqueado]}
          />
        </View>
        <Pressable
          accessibilityRole="button"
          accessibilityLabel="Agregar producto"
          disabled={!producto || deshabilitado || resolviendo}
          onPress={confirmar}
          style={({ pressed }) => [estilos.agregar, (!producto || deshabilitado) && { opacity: 0.4 }, pressed && { opacity: 0.8 }]}
        >
          <Feather name="check" size={22} color="#FFFFFF" />
        </Pressable>
      </View>

      {error ? <Text accessibilityRole="alert" style={estilos.error}>{error}</Text> : null}
    </View>
  );
}

const estilos = StyleSheet.create({
  contenedor: { backgroundColor: colores.fondo, borderRadius: radio.md, padding: 10, gap: 8 },
  fila: { flexDirection: "row", gap: 8, alignItems: "flex-end" },
  input: {
    minHeight: 44, borderRadius: radio.sm, borderWidth: 1, borderColor: colores.borde,
    backgroundColor: colores.tarjeta, paddingHorizontal: 10, fontSize: 15, color: colores.texto,
  },
  codigo: { fontVariant: ["tabular-nums"], fontWeight: "700" },
  buscador: { flex: 1, flexDirection: "row", alignItems: "center", gap: 6 },
  buscadorInput: { flex: 1, fontSize: 15, color: colores.texto, paddingVertical: 8 },
  bloqueado: { backgroundColor: "#F0F1F6" },
  resultados: { backgroundColor: colores.tarjeta, borderRadius: radio.sm, borderWidth: 1, borderColor: colores.primarioBorde, overflow: "hidden" },
  resultado: { flexDirection: "row", alignItems: "center", gap: 8, paddingHorizontal: 12, paddingVertical: 10 },
  resultadoBorde: { borderTopWidth: 1, borderTopColor: colores.borde },
  resultadoTitulo: { fontSize: 14, fontWeight: "600", color: colores.texto },
  resultadoPrecio: { fontSize: 14, fontWeight: "700", color: colores.primario },
  descripcion: { minHeight: 44, justifyContent: "center", borderRadius: radio.sm, backgroundColor: "#ECEDF4", paddingHorizontal: 10, paddingVertical: 6, gap: 2 },
  descripcionTexto: { fontSize: 14, fontWeight: "700", color: colores.texto },
  descripcionVacia: { fontSize: 14, color: colores.deshabilitado },
  meta: { fontSize: 12, color: colores.textoSuave },
  mini: { fontSize: 10, fontWeight: "700", letterSpacing: 0.6, textTransform: "uppercase", color: colores.textoSuave, marginBottom: 4 },
  agregar: { width: 48, height: 44, borderRadius: radio.sm, backgroundColor: colores.exito, alignItems: "center", justifyContent: "center" },
  error: { fontSize: 13, color: colores.peligro, fontWeight: "500" },
});
