import Feather from "@expo/vector-icons/Feather";
import { useEffect, useMemo, useState } from "react";
import { FlatList, Modal, Pressable, StyleSheet, Text, TextInput, View } from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import type { EmpleadoPrefactura } from "@/api/prefacturas";
import { colores, radio } from "@/tema";
import { Boton, BotonIcono, Vacio } from "./ui";

export const MAX_EMPLEADOS = 3;

export function ModalEmpleados({ visible, empleados, seleccionados, onConfirmar, onCerrar }: {
  visible: boolean;
  empleados: EmpleadoPrefactura[];
  seleccionados: number[];
  onConfirmar: (ids: number[]) => void;
  onCerrar: () => void;
}) {
  const [filtro, setFiltro] = useState("");
  const [marcados, setMarcados] = useState<number[]>(seleccionados);

  useEffect(() => { if (visible) { setMarcados(seleccionados); setFiltro(""); } }, [visible, seleccionados]);

  const visibles = useMemo(() => {
    const texto = filtro.trim().toLowerCase();
    return texto ? empleados.filter((item) => item.name.toLowerCase().includes(texto) || String(item.code) === texto) : empleados;
  }, [empleados, filtro]);

  const alternar = (code: number) => setMarcados((actual) => actual.includes(code)
    ? actual.filter((item) => item !== code)
    : actual.length >= MAX_EMPLEADOS ? actual : [...actual, code]);

  return (
    <Modal visible={visible} animationType="slide" presentationStyle="pageSheet" onRequestClose={onCerrar}>
      <SafeAreaView style={estilos.contenedor} edges={["top", "bottom"]}>
        <View style={estilos.encabezado}>
          <View>
            <Text style={estilos.titulo}>Atendido por</Text>
            <Text style={estilos.subtitulo}>{marcados.length} de {MAX_EMPLEADOS} seleccionados</Text>
          </View>
          <BotonIcono icono="x" etiqueta="Cerrar" onPress={onCerrar} />
        </View>
        <View style={estilos.buscador}>
          <Feather name="search" size={18} color={colores.textoSuave} />
          <TextInput value={filtro} onChangeText={setFiltro} placeholder="Buscar empleado" placeholderTextColor={colores.deshabilitado} style={estilos.buscadorInput} autoCorrect={false} />
        </View>
        <FlatList
          data={visibles}
          keyExtractor={(item) => String(item.code)}
          keyboardShouldPersistTaps="handled"
          contentContainerStyle={{ paddingHorizontal: 16, paddingBottom: 16 }}
          ItemSeparatorComponent={() => <View style={{ height: 8 }} />}
          ListEmptyComponent={<Vacio icono="users" titulo="No hay empleados que coincidan" />}
          renderItem={({ item }) => {
            const activo = marcados.includes(item.code);
            const bloqueado = !activo && marcados.length >= MAX_EMPLEADOS;
            return (
              <Pressable
                accessibilityRole="checkbox"
                accessibilityState={{ checked: activo, disabled: bloqueado }}
                onPress={() => alternar(item.code)}
                style={[estilos.item, activo && estilos.itemActivo, bloqueado && { opacity: 0.45 }]}
              >
                <View style={[estilos.check, activo && estilos.checkActivo]}>
                  {activo ? <Feather name="check" size={14} color="#FFFFFF" /> : null}
                </View>
                <Text style={estilos.nombre} numberOfLines={1}>{item.name}</Text>
                <Text style={estilos.codigo}>#{item.code}</Text>
              </Pressable>
            );
          }}
        />
        <View style={estilos.pie}>
          <Boton titulo="Limpiar" variante="secundario" onPress={() => setMarcados([])} estilo={{ flex: 1 }} />
          <Boton titulo="Listo" icono="check" onPress={() => onConfirmar(marcados)} estilo={{ flex: 2 }} />
        </View>
      </SafeAreaView>
    </Modal>
  );
}

const estilos = StyleSheet.create({
  contenedor: { flex: 1, backgroundColor: colores.fondo },
  encabezado: { flexDirection: "row", alignItems: "center", justifyContent: "space-between", paddingHorizontal: 16, paddingTop: 8 },
  titulo: { fontSize: 20, fontWeight: "800", color: colores.texto },
  subtitulo: { fontSize: 13, color: colores.textoSuave, marginTop: 2 },
  buscador: {
    flexDirection: "row", alignItems: "center", gap: 10, margin: 16, paddingHorizontal: 14, minHeight: 50,
    borderRadius: radio.md, borderWidth: 1, borderColor: colores.primarioBorde, backgroundColor: colores.tarjeta,
  },
  buscadorInput: { flex: 1, fontSize: 16, color: colores.texto, paddingVertical: 10 },
  item: {
    flexDirection: "row", alignItems: "center", gap: 12, backgroundColor: colores.tarjeta, borderRadius: radio.md,
    borderWidth: 1, borderColor: colores.borde, paddingHorizontal: 14, minHeight: 54,
  },
  itemActivo: { borderColor: colores.primario, backgroundColor: colores.primarioSuave },
  check: { width: 22, height: 22, borderRadius: 6, borderWidth: 2, borderColor: colores.primarioBorde, alignItems: "center", justifyContent: "center" },
  checkActivo: { backgroundColor: colores.primario, borderColor: colores.primario },
  nombre: { flex: 1, fontSize: 15, fontWeight: "600", color: colores.texto },
  codigo: { fontSize: 13, color: colores.textoSuave },
  pie: { flexDirection: "row", gap: 12, padding: 16, borderTopWidth: 1, borderTopColor: colores.borde, backgroundColor: colores.tarjeta },
});
