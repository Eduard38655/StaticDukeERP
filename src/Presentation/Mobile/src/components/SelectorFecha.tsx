import DateTimePicker, { DateTimePickerAndroid } from "@react-native-community/datetimepicker";
import { useState } from "react";
import { Modal, Platform, Pressable, StyleSheet, View } from "react-native";
import { aIsoLocal, desdeIsoLocal, fechaCorta } from "@/lib/formato";
import { colores, radio } from "@/tema";
import { Boton, CampoSelector } from "./ui";

export function SelectorFecha({ etiqueta, valor, onCambiar, deshabilitado, estilo }: {
  etiqueta: string;
  valor: string;
  onCambiar: (iso: string) => void;
  deshabilitado?: boolean;
  estilo?: object;
}) {
  const [abiertoIos, setAbiertoIos] = useState(false);
  const [temporal, setTemporal] = useState(new Date());

  const abrir = () => {
    const inicial = valor ? desdeIsoLocal(valor) : new Date();
    if (Platform.OS === "android") {
      DateTimePickerAndroid.open({
        value: inicial,
        mode: "date",
        onValueChange: (_evento, fecha) => onCambiar(aIsoLocal(fecha)),
      });
      return;
    }
    setTemporal(inicial);
    setAbiertoIos(true);
  };

  return (
    <>
      <CampoSelector
        etiqueta={etiqueta}
        valor={fechaCorta(valor)}
        placeholder="Sin fecha"
        icono="calendar"
        onPress={abrir}
        deshabilitado={deshabilitado}
        estilo={estilo}
        onLimpiar={() => onCambiar("")}
      />
      {Platform.OS === "ios" ? (
        <Modal visible={abiertoIos} transparent animationType="fade" onRequestClose={() => setAbiertoIos(false)}>
          <Pressable style={estilos.velo} onPress={() => setAbiertoIos(false)} />
          <View style={estilos.hoja}>
            <DateTimePicker value={temporal} mode="date" display="inline" accentColor={colores.primario}
              onValueChange={(_evento, fecha) => setTemporal(fecha)} />
            <Boton titulo="Listo" onPress={() => { onCambiar(aIsoLocal(temporal)); setAbiertoIos(false); }} />
          </View>
        </Modal>
      ) : null}
    </>
  );
}

const estilos = StyleSheet.create({
  velo: { position: "absolute", top: 0, right: 0, bottom: 0, left: 0, backgroundColor: "rgba(20, 21, 43, 0.35)" },
  hoja: {
    position: "absolute", left: 0, right: 0, bottom: 0, backgroundColor: colores.tarjeta,
    borderTopLeftRadius: radio.xl, borderTopRightRadius: radio.xl, padding: 16, paddingBottom: 36, gap: 12,
  },
});
