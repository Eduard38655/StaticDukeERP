import Feather from "@expo/vector-icons/Feather";
import { Stack, useLocalSearchParams, useNavigation } from "expo-router";
import { usePreventRemove } from "expo-router/react-navigation";
import { useEffect, useMemo, useRef, useState } from "react";
import { ActivityIndicator, Alert, KeyboardAvoidingView, Platform, ScrollView, StyleSheet, Text, View } from "react-native";
import { useSafeAreaInsets } from "react-native-safe-area-context";
import { buscarVehiculos, descripcionVehiculo, obtenerProducto, obtenerVehiculo, type Producto, type Vehiculo } from "@/api/catalogos";
import {
  actualizarPrefactura, cerrarPrefactura, crearPrefactura, ETIQUETAS_ESTADO, obtenerEmpleados, obtenerPrefactura,
  type EmpleadoPrefactura, type GuardarPrefactura, type Prefactura,
} from "@/api/prefacturas";
import { AgregarProducto } from "@/components/AgregarProducto";
import { LineaEditable, type LineaBorrador } from "@/components/LineaEditable";
import { ModalBusqueda } from "@/components/ModalBusqueda";
import { ModalEmpleados } from "@/components/ModalEmpleados";
import { SelectorOpciones } from "@/components/SelectorOpciones";
import { Aviso, Boton, Campo, CampoSelector, InsigniaEstado, Tarjeta, Vacio } from "@/components/ui";
import { calcularTotales, type Totales } from "@/lib/calculos";
import { CODIGO_POR_DEFECTO, codigoIntervaloVehiculo, codigoTiempoVehiculo, etiquetaTiempo, kmIntervalo, OPCIONES_INTERVALO, OPCIONES_TIEMPO, proximoCambioKm } from "@/lib/cambioAceite";
import { dinero, fechaCorta, leerNumero, numero } from "@/lib/formato";
import { esCancelacion, mensajeError } from "@/lib/http";
import { colores, radio, sombra } from "@/tema";

interface Formulario {
  vehiculo: Vehiculo | null;
  /** KMS / MILLAS (invdbfprefactura.kms_anterior). */
  kilometraje: string;
  /** Códigos legacy de «Cambios cada» y «Tiempo»; Próx. Cambio y su fecha los calcula el backend. */
  codigoIntervalo: number;
  codigoTiempo: number;
  fosa: string;
  empleados: number[];
  comentario: string;
  lineas: LineaBorrador[];
}

const FORMULARIO_VACIO: Formulario = {
  vehiculo: null, kilometraje: "", codigoIntervalo: CODIGO_POR_DEFECTO, codigoTiempo: CODIGO_POR_DEFECTO, fosa: "", empleados: [], comentario: "", lineas: [],
};

// Huella comparable del formulario para saber si hay cambios sin guardar.
function huella(form: Formulario): string {
  return JSON.stringify({
    vehiculo: form.vehiculo?.codVeh ?? 0,
    kilometraje: leerNumero(form.kilometraje) || 0,
    codigoIntervalo: form.codigoIntervalo,
    codigoTiempo: form.codigoTiempo,
    fosa: form.fosa,
    empleados: [...form.empleados].sort((a, b) => a - b),
    comentario: form.comentario,
    lineas: form.lineas.map(({ productId, quantity, unitPrice, discountPercent }) => ({ productId, quantity, unitPrice, discountPercent })),
  });
}


export default function EditorPrefactura() {
  const { numero: parametro } = useLocalSearchParams<{ numero: string }>();
  const navigation = useNavigation();
  const insets = useSafeAreaInsets();
  const scrollRef = useRef<ScrollView>(null);
  const numeroInicial = parametro && /^\d+$/.test(parametro) ? Number(parametro) : null;

  const [cargado, setCargado] = useState<Prefactura | null>(null);
  const [cargando, setCargando] = useState(numeroInicial !== null);
  const [errorCarga, setErrorCarga] = useState<string | null>(null);
  const [form, setForm] = useState<Formulario>(FORMULARIO_VACIO);
  const [huellaGuardada, setHuellaGuardada] = useState(huella(FORMULARIO_VACIO));
  const [empleados, setEmpleados] = useState<EmpleadoPrefactura[]>([]);
  const [modal, setModal] = useState<"vehiculo" | "empleados" | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [cerrando, setCerrando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [exito, setExito] = useState<string | null>(null);
  const [intento, setIntento] = useState(0);

  const numeroActual = cargado?.number ?? null;
  const editable = !cargado || cargado.isEditable;
  const ocupado = guardando || cerrando;
  const hayCambios = editable && huella(form) !== huellaGuardada;

  // ==========================================
  // CARGA
  // ==========================================

  useEffect(() => {
    const controlador = new AbortController();
    void obtenerEmpleados(controlador.signal).then(setEmpleados).catch((razon: unknown) => {
      if (!esCancelacion(razon)) setError(mensajeError(razon, "No se pudieron cargar los empleados."));
    });
    return () => controlador.abort();
  }, []);

  useEffect(() => {
    if (numeroInicial === null) return;
    const controlador = new AbortController();
    setCargando(true);
    setErrorCarga(null);
    void (async () => {
      try {
        const prefactura = await obtenerPrefactura(numeroInicial, controlador.signal);
        await aplicarPrefactura(prefactura, controlador.signal);
      } catch (razon) {
        if (!esCancelacion(razon)) setErrorCarga(mensajeError(razon, "No se pudo abrir la pre-factura."));
      } finally {
        if (!controlador.signal.aborted) setCargando(false);
      }
    })();
    return () => controlador.abort();
  }, [numeroInicial, intento]);

  // Llena el formulario desde la respuesta de la API. Si sigue abierta se consultan vehículo
  // y productos para conocer disponibilidad e ITBIS, igual que en Web.
  async function aplicarPrefactura(prefactura: Prefactura, signal?: AbortSignal) {
    let vehiculo: Vehiculo | null = null;
    let productos: Array<Producto | null> = prefactura.lines.map(() => null);
    if (prefactura.isEditable) {
      if (prefactura.vehicleId <= 0) throw new Error("La placa de esta pre-factura ya no está asociada a un vehículo.");
      [vehiculo, ...productos] = await Promise.all([
        obtenerVehiculo(prefactura.vehicleId, signal),
        ...prefactura.lines.map((linea) => obtenerProducto(linea.productId, signal).catch(() => null)),
      ]);
    }
    const nuevo: Formulario = {
      vehiculo,
      kilometraje: prefactura.currentMileage > 0 ? String(prefactura.currentMileage) : "",
      codigoIntervalo: prefactura.changeIntervalCode || (vehiculo ? codigoIntervaloVehiculo(vehiculo.kmsCam) : CODIGO_POR_DEFECTO),
      codigoTiempo: prefactura.changeTimeCode || (vehiculo ? codigoTiempoVehiculo(vehiculo.tieCam) : CODIGO_POR_DEFECTO),
      fosa: prefactura.serviceBay.trim(),
      empleados: prefactura.employeeIds,
      comentario: prefactura.comment,
      lineas: prefactura.lines.map((linea, indice) => ({
        productId: linea.productId,
        description: linea.description.trim(),
        unit: linea.unit.trim(),
        stock: productos[indice]?.exiPro ?? 0,
        taxable: productos[indice] ? productos[indice].itbPro === 1 : linea.tax > 0,
        quantity: linea.quantity,
        unitPrice: linea.unitPrice,
        discountPercent: linea.discountPercent,
      })),
    };
    setCargado(prefactura);
    setForm(nuevo);
    setHuellaGuardada(huella(nuevo));
  }

  // ==========================================
  // EDICIÓN
  // ==========================================

  const cambiar = (cambios: Partial<Formulario>) => {
    setForm((actual) => ({ ...actual, ...cambios }));
    setExito(null);
  };

  const elegirVehiculo = (vehiculo: Vehiculo) => {
    // Como el legacy: al elegir la placa, los combos toman lo configurado en el vehículo.
    cambiar({
      vehiculo,
      codigoIntervalo: codigoIntervaloVehiculo(vehiculo.kmsCam),
      codigoTiempo: codigoTiempoVehiculo(vehiculo.tieCam),
    });
    setModal(null);
  };

  const agregarProducto = (producto: Producto, cantidad: number, precio: number): string | null => {
    const existente = form.lineas.find((linea) => linea.productId === producto.codPro);
    const solicitada = (existente?.quantity ?? 0) + cantidad;
    const nombre = producto.desPro.trim();
    if (producto.exiPro <= 0) return `El producto ${nombre} no tiene disponibilidad y no se puede agregar.`;
    if (solicitada > producto.exiPro) return `No hay disponibilidad suficiente de ${nombre}. Disponible: ${numero(producto.exiPro)}.`;
    cambiar({
      lineas: existente
        ? form.lineas.map((linea) => linea.productId === producto.codPro ? { ...linea, quantity: solicitada, stock: producto.exiPro } : linea)
        : [...form.lineas, {
          productId: producto.codPro, description: nombre, unit: producto.abrUni.trim(), stock: producto.exiPro,
          taxable: producto.itbPro === 1, quantity: cantidad, unitPrice: precio, discountPercent: 0,
        }],
    });
    setError(null);
    return null;
  };

  const cambiarLinea = (productId: number, cambios: Partial<LineaBorrador>): string | null => {
    const linea = form.lineas.find((item) => item.productId === productId);
    if (!linea) return null;
    if (cambios.quantity !== undefined && cambios.quantity > linea.stock) {
      const mensaje = `No hay disponibilidad suficiente de ${linea.description}. Disponible: ${numero(linea.stock)}.`;
      setError(mensaje);
      return mensaje;
    }
    setError(null);
    cambiar({ lineas: form.lineas.map((item) => item.productId === productId ? { ...item, ...cambios } : item) });
    return null;
  };

  const quitarLinea = (linea: LineaBorrador) => Alert.alert(
    "Quitar producto",
    `¿Quitar ${linea.description} de la pre-factura?`,
    [{ text: "Cancelar", style: "cancel" }, {
      text: "Quitar", style: "destructive",
      onPress: () => cambiar({ lineas: form.lineas.filter((item) => item.productId !== linea.productId) }),
    }],
  );

  // ==========================================
  // GUARDAR Y CERRAR
  // ==========================================

  const mostrarError = (mensaje: string) => {
    setError(mensaje);
    scrollRef.current?.scrollTo({ y: 0, animated: true });
  };

  const guardar = async () => {
    if (ocupado || !editable) return;
    setExito(null);
    if (!form.vehiculo) { mostrarError("Selecciona el vehículo que recibirá el servicio."); return; }
    const kilometraje = leerNumero(form.kilometraje);
    if (!Number.isFinite(kilometraje) || kilometraje <= 0 || !Number.isInteger(kilometraje)) {
      mostrarError("Escribe el kilometraje actual del vehículo."); return;
    }
    if (form.lineas.length === 0) { mostrarError("Agrega al menos un producto a la pre-factura."); return; }
    if (form.lineas.some((l) => l.quantity <= 0 || l.unitPrice < 0 || l.discountPercent < 0 || l.discountPercent > 100)) {
      mostrarError("Revisa cantidad, precio y descuento de los productos."); return;
    }
    // printSticker se envía fijo en false, igual que Web: ya no se imprime nada automático.
    const datos: GuardarPrefactura = {
      vehicleId: form.vehiculo.codVeh,
      currentMileage: kilometraje,
      changeIntervalCode: form.codigoIntervalo,
      changeTimeCode: form.codigoTiempo,
      serviceBay: form.fosa,
      employeeIds: form.empleados,
      comment: form.comentario,
      printSticker: false,
      lines: form.lineas.map(({ productId, quantity, unitPrice, discountPercent }) => ({ productId, quantity, unitPrice, discountPercent })),
    };
    setGuardando(true);
    setError(null);
    try {
      const respuesta = numeroActual ? await actualizarPrefactura(numeroActual, datos) : await crearPrefactura(datos);
      await aplicarPrefactura(respuesta).catch(() => {
        setCargado(respuesta);
        setHuellaGuardada(huella(form));
      });
      setExito(`Pre-factura #${respuesta.number} guardada.`);
      scrollRef.current?.scrollTo({ y: 0, animated: true });
    } catch (razon) {
      mostrarError(mensajeError(razon, "No se pudo guardar la pre-factura."));
    } finally {
      setGuardando(false);
    }
  };

  const ejecutarCierre = async (numeroCerrar: number) => {
    setCerrando(true);
    setError(null);
    try {
      const cerrada = await cerrarPrefactura(numeroCerrar);
      await aplicarPrefactura(cerrada);
      setExito(`Pre-factura #${cerrada.number} cerrada. Ya puede facturarse desde caja.`);
      scrollRef.current?.scrollTo({ y: 0, animated: true });
    } catch (razon) {
      try { await aplicarPrefactura(await obtenerPrefactura(numeroCerrar)); } catch { /* Conserva el error original. */ }
      mostrarError(mensajeError(razon, "No se pudo cerrar la pre-factura."));
    } finally {
      setCerrando(false);
    }
  };

  const solicitarCierre = () => {
    if (!numeroActual || ocupado) return;
    if (hayCambios) {
      mostrarError("Guarda los cambios antes de cerrar la pre-factura.");
      return;
    }
    Alert.alert(
      `Cerrar pre-factura #${numeroActual}`,
      "Una vez cerrada ya no se podrá modificar y quedará lista para facturar.",
      [{ text: "Cancelar", style: "cancel" }, { text: "Cerrar", style: "destructive", onPress: () => void ejecutarCierre(numeroActual) }],
    );
  };

  // Evita perder cambios al salir con el botón atrás.
  usePreventRemove(hayCambios && !ocupado, ({ data }) => {
    Alert.alert("Cambios sin guardar", "Si sales ahora se perderán los cambios de esta pre-factura.", [
      { text: "Seguir editando", style: "cancel" },
      { text: "Descartar", style: "destructive", onPress: () => navigation.dispatch(data.action) },
    ]);
  });

  // ==========================================
  // VISTA
  // ==========================================

  const totales: Totales = useMemo(() => cargado && !cargado.isEditable
    ? { subtotal: cargado.subtotal, discount: cargado.discount, tax: cargado.tax, total: cargado.total }
    : calcularTotales(form.lineas), [cargado, form.lineas]);

  const kilometrajeActual = leerNumero(form.kilometraje);
  const proximoKm = proximoCambioKm(Number.isFinite(kilometrajeActual) ? kilometrajeActual : 0, form.codigoIntervalo);
  const nombresEmpleados = form.empleados
    .map((code) => empleados.find((item) => item.code === code)?.name ?? `#${code}`)
    .join(", ");

  const titulo = numeroActual ? `Pre-factura #${numeroActual}` : "Nueva pre-factura";

  if (cargando || errorCarga) {
    return (
      <View style={{ flex: 1, justifyContent: "center", padding: 24, gap: 16 }}>
        <Stack.Screen options={{ title: numeroInicial ? `Pre-factura #${numeroInicial}` : "Pre-factura" }} />
        {cargando ? <ActivityIndicator size="large" color={colores.primario} /> : (
          <>
            <Aviso tipo="error" mensaje={errorCarga ?? ""} />
            <Boton titulo="Reintentar" icono="refresh-cw" variante="secundario" onPress={() => setIntento((n) => n + 1)} />
          </>
        )}
      </View>
    );
  }

  return (
    <KeyboardAvoidingView style={{ flex: 1 }} behavior={Platform.OS === "ios" ? "padding" : "height"} keyboardVerticalOffset={Platform.OS === "ios" ? 100 : 0}>
      <Stack.Screen options={{ title: titulo }} />
      <ScrollView
        ref={scrollRef}
        contentContainerStyle={{ padding: 16, gap: 14, paddingBottom: 24 }}
        keyboardShouldPersistTaps="handled"
        keyboardDismissMode="interactive"
      >
        {cargado ? (
          <View style={estilos.estado}>
            <InsigniaEstado estado={cargado.status} />
            <Text style={estilos.estadoTexto}>
              {fechaCorta(cargado.date)}{cargado.invoiceNumber ? ` · Factura ${cargado.invoiceNumber}` : ""}
              {!cargado.isEditable ? ` · ${ETIQUETAS_ESTADO[cargado.status]}, solo lectura` : ""}
            </Text>
          </View>
        ) : null}
        {exito ? <Aviso tipo="exito" mensaje={exito} onCerrar={() => setExito(null)} /> : null}
        {error ? <Aviso tipo="error" mensaje={error} onCerrar={() => setError(null)} /> : null}

        {/* VEHÍCULO Y SERVICIO */}
        <Tarjeta titulo="Vehículo y servicio" icono="truck">
          {editable ? (
            <CampoSelector
              etiqueta="Placa o vehículo"
              valor={form.vehiculo ? `${form.vehiculo.plaVeh.trim()} · ${descripcionVehiculo(form.vehiculo)}` : ""}
              placeholder="Buscar por placa, vehículo o cliente"
              icono="search"
              onPress={() => setModal("vehiculo")}
              deshabilitado={ocupado}
            />
          ) : null}
          <FichaVehiculo vehiculo={form.vehiculo} prefactura={cargado} />
          <View style={estilos.filaCampos}>
            <Campo
              etiqueta="KMS / MILLAS"
              value={form.kilometraje}
              onChangeText={(texto) => {
                cambiar({ kilometraje: texto.replace(/[^\d]/g, "") });
              }}
              keyboardType="number-pad"
              placeholder="Ej. 85000"
              editable={editable && !ocupado}
              estilo={{ flex: 1.3 }}
            />
            <Campo
              etiqueta="Fosa"
              value={form.fosa}
              onChangeText={(texto) => cambiar({ fosa: texto.replace(/\D/g, "").slice(0, 2) })}
              keyboardType="number-pad"
              maxLength={2}
              placeholder="Ej. 3"
              editable={editable && !ocupado}
              estilo={{ flex: 0.7 }}
            />
          </View>
          <SelectorOpciones
            etiqueta="Cambios cada"
            opciones={OPCIONES_INTERVALO}
            valor={form.codigoIntervalo}
            onCambiar={(codigoIntervalo) => cambiar({ codigoIntervalo })}
            deshabilitado={!editable || ocupado}
          />
          <SelectorOpciones
            etiqueta="Tiempo"
            opciones={OPCIONES_TIEMPO}
            valor={form.codigoTiempo}
            onCambiar={(codigoTiempo) => cambiar({ codigoTiempo })}
            deshabilitado={!editable || ocupado}
          />
          <Campo
            etiqueta="Próx. Cambio"
            value={proximoKm > 0 ? numero(proximoKm) : ""}
            editable={false}
            placeholder="Escribe KMS / MILLAS"
          />
          <CampoSelector
            etiqueta="Atendido por"
            valor={nombresEmpleados}
            placeholder="Seleccionar hasta 3 empleados"
            icono="users"
            onPress={() => setModal("empleados")}
            deshabilitado={!editable || ocupado}
            onLimpiar={() => cambiar({ empleados: [] })}
          />
        </Tarjeta>

        {/* PRODUCTOS */}
        <Tarjeta
          titulo={`Productos y servicios${form.lineas.length ? ` (${form.lineas.length})` : ""}`}
          icono="package"
        >
          {editable ? <AgregarProducto onAgregar={agregarProducto} deshabilitado={ocupado} /> : null}
          {form.lineas.length === 0
            ? <Vacio icono="tool" titulo="Sin productos" detalle={editable ? "Escribe el código y presiona Enter, o busca por descripción." : undefined} />
            : (
              <View style={estilos.cuadricula}>
                {form.lineas.map((linea, indice) => (
                  <View key={linea.productId} style={estilos.celda}>
                    <LineaEditable
                      linea={linea}
                      indice={indice}
                      editable={editable && !ocupado}
                      onCambiar={(cambios) => cambiarLinea(linea.productId, cambios)}
                      onQuitar={() => quitarLinea(linea)}
                    />
                  </View>
                ))}
              </View>
            )}
          <Text style={estilos.nota}>El precio incluye ITBIS cuando el producto está gravado.</Text>
        </Tarjeta>

        <Tarjeta titulo="Comentario" icono="message-square">
          <Campo
            etiqueta="Observaciones"
            value={form.comentario}
            onChangeText={(texto) => cambiar({ comentario: texto })}
            maxLength={400}
            multiline
            placeholder="Observaciones para el taller o la caja…"
            editable={editable && !ocupado}
            ayuda={editable ? `${form.comentario.length}/400` : undefined}
          />
        </Tarjeta>

        <Tarjeta titulo="Resumen" icono="dollar-sign">
          <FilaTotal etiqueta="Subtotal" valor={totales.subtotal} />
          <FilaTotal etiqueta="Descuento" valor={totales.discount} />
          <FilaTotal etiqueta="ITBIS" valor={totales.tax} />
          <View style={estilos.separador} />
          <FilaTotal etiqueta="Total" valor={totales.total} destacado />
        </Tarjeta>

        {editable && numeroActual ? (
          <Boton titulo="Cerrar pre-factura" icono="lock" variante="secundario" onPress={solicitarCierre} cargando={cerrando} deshabilitado={guardando} />
        ) : null}
      </ScrollView>

      {editable ? (
        <View style={[estilos.barra, { paddingBottom: 12 + insets.bottom }]}>
          <View style={{ flex: 1 }}>
            <Text style={estilos.barraEtiqueta}>Total</Text>
            <Text style={estilos.barraTotal}>{dinero(totales.total)}</Text>
          </View>
          <Boton
            titulo={numeroActual ? "Guardar cambios" : "Guardar"}
            icono="save"
            onPress={() => void guardar()}
            cargando={guardando}
            deshabilitado={cerrando || (numeroActual !== null && !hayCambios)}
            estilo={{ minWidth: 170 }}
          />
        </View>
      ) : null}

      <ModalBusqueda<Vehiculo>
        visible={modal === "vehiculo"}
        titulo="Seleccionar vehículo"
        placeholder="Placa, vehículo o cliente"
        mayusculas
        buscar={async (texto, signal) => (await buscarVehiculos(texto, signal)).items.filter((item) => item.nulo === 0)}
        claveItem={(item) => String(item.codVeh)}
        onSeleccionar={elegirVehiculo}
        onCerrar={() => setModal(null)}
        renderItem={(item) => (
          <View style={{ gap: 3 }}>
            <Text style={estilos.placa}>{item.plaVeh.trim()}</Text>
            <Text style={estilos.detalle} numberOfLines={1}>{descripcionVehiculo(item)}{item.anoVeh ? ` · ${item.anoVeh}` : ""}</Text>
            <Text style={estilos.detalle} numberOfLines={1}>{item.nomCli.trim()}</Text>
          </View>
        )}
      />
      <ModalEmpleados
        visible={modal === "empleados"}
        empleados={empleados}
        seleccionados={form.empleados}
        onCerrar={() => setModal(null)}
        onConfirmar={(ids) => { cambiar({ empleados: ids }); setModal(null); }}
      />
    </KeyboardAvoidingView>
  );
}

function FichaVehiculo({ vehiculo, prefactura }: { vehiculo: Vehiculo | null; prefactura: Prefactura | null }) {
  if (!vehiculo && !prefactura) return null;
  const placa = vehiculo?.plaVeh.trim() ?? prefactura?.plate.trim() ?? "";
  const descripcion = vehiculo ? descripcionVehiculo(vehiculo) : prefactura?.vehicleDescription.trim() ?? "";
  const cliente = vehiculo?.nomCli.trim() ?? prefactura?.clientName.trim() ?? "";
  return (
    <View style={estilos.ficha}>
      <Text style={estilos.fichaPlaca}>{placa || "Sin placa"}</Text>
      {descripcion ? <Text style={estilos.detalle}>{descripcion}{vehiculo?.anoVeh ? ` · ${vehiculo.anoVeh}` : ""}</Text> : null}
      {cliente ? (
        <View style={estilos.fichaFila}>
          <Feather name="user" size={14} color={colores.primario} />
          <Text style={[estilos.detalle, { flex: 1 }]} numberOfLines={1}>{cliente}</Text>
        </View>
      ) : null}
      {vehiculo ? (
        <View style={estilos.fichaFila}>
          <Feather name="refresh-cw" size={14} color={colores.primario} />
          <Text style={estilos.detalle}>
            Cambio cada {numero(kmIntervalo(codigoIntervaloVehiculo(vehiculo.kmsCam)))} km · {etiquetaTiempo(codigoTiempoVehiculo(vehiculo.tieCam))}
          </Text>
        </View>
      ) : null}
    </View>
  );
}

function FilaTotal({ etiqueta, valor, destacado }: { etiqueta: string; valor: number; destacado?: boolean }) {
  return (
    <View style={estilos.filaTotal}>
      <Text style={[estilos.totalEtiqueta, destacado && { color: colores.texto, fontWeight: "800", fontSize: 17 }]}>{etiqueta}</Text>
      <Text style={[estilos.totalValor, destacado && { fontSize: 20, color: colores.primario }]}>{dinero(valor)}</Text>
    </View>
  );
}

const estilos = StyleSheet.create({
  estado: { flexDirection: "row", alignItems: "center", gap: 10, flexWrap: "wrap" },
  estadoTexto: { fontSize: 13, color: colores.textoSuave, flexShrink: 1 },
  filaCampos: { flexDirection: "row", gap: 12 },
  ficha: { backgroundColor: colores.primarioSuave, borderRadius: radio.md, borderWidth: 1, borderColor: colores.primarioBorde, padding: 14, gap: 6 },
  fichaPlaca: { fontSize: 22, fontWeight: "800", color: colores.texto, letterSpacing: 0.5 },
  fichaFila: { flexDirection: "row", alignItems: "center", gap: 8 },
  placa: { fontSize: 17, fontWeight: "800", color: colores.texto, letterSpacing: 0.4 },
  detalle: { fontSize: 14, color: colores.textoSuave },
  cuadricula: { flexDirection: "row", flexWrap: "wrap", justifyContent: "space-between", rowGap: 10 },
  celda: { width: "48.6%" },
  nota: { fontSize: 12, color: colores.textoSuave, textAlign: "center" },
  filaTotal: { flexDirection: "row", justifyContent: "space-between", alignItems: "center" },
  totalEtiqueta: { fontSize: 15, color: colores.textoSuave },
  totalValor: { fontSize: 15, fontWeight: "700", color: colores.texto, fontVariant: ["tabular-nums"] },
  separador: { height: 1, backgroundColor: colores.borde },
  barra: {
    flexDirection: "row", alignItems: "center", gap: 12, paddingHorizontal: 16, paddingTop: 12,
    backgroundColor: colores.tarjeta, borderTopWidth: 1, borderTopColor: colores.borde, ...sombra,
  },
  barraEtiqueta: { fontSize: 11, fontWeight: "700", letterSpacing: 0.8, textTransform: "uppercase", color: colores.textoSuave },
  barraTotal: { fontSize: 20, fontWeight: "800", color: colores.texto },
});
