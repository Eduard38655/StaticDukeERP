import { useState } from "react";
import { KeyboardAvoidingView, Platform, ScrollView, Text } from "react-native";
import { Aviso, Boton, Campo, Tarjeta } from "@/components/ui";
import { mensajeError } from "@/lib/http";
import { useSesion } from "@/sesion/SesionContext";
import { colores } from "@/tema";

export default function CambiarClave() {
  const { cambiarClave, salir } = useSesion();
  const [actual, setActual] = useState("");
  const [nueva, setNueva] = useState("");
  const [confirmacion, setConfirmacion] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Mismas reglas que Web (api/usuarios.ts → cambiarClave).
  const enviar = async () => {
    if (!actual) { setError("Escribe tu clave actual."); return; }
    if (nueva.length < 4 || nueva.length > 128 || !nueva.trim()) { setError("La nueva clave debe tener entre 4 y 128 caracteres."); return; }
    if (nueva !== confirmacion) { setError("La confirmación no coincide."); return; }
    setEnviando(true);
    setError(null);
    try {
      await cambiarClave(actual, nueva, confirmacion);
    } catch (razon) {
      setError(mensajeError(razon, "No se pudo cambiar la clave."));
      setEnviando(false);
    }
  };

  return (
    <KeyboardAvoidingView style={{ flex: 1 }} behavior={Platform.OS === "ios" ? "padding" : undefined}>
      <ScrollView contentContainerStyle={{ padding: 16, gap: 16 }} keyboardShouldPersistTaps="handled">
        <Text style={{ fontSize: 15, color: colores.textoSuave, lineHeight: 22 }}>
          Por seguridad debes cambiar tu clave antes de continuar.
        </Text>
        {error ? <Aviso tipo="error" mensaje={error} onCerrar={() => setError(null)} /> : null}
        <Tarjeta>
          <Campo etiqueta="Clave actual" value={actual} onChangeText={setActual} secureTextEntry autoCapitalize="none" />
          <Campo etiqueta="Nueva clave" value={nueva} onChangeText={setNueva} secureTextEntry autoCapitalize="none" />
          <Campo etiqueta="Confirmar nueva clave" value={confirmacion} onChangeText={setConfirmacion} secureTextEntry autoCapitalize="none"
            returnKeyType="go" onSubmitEditing={() => void enviar()} />
        </Tarjeta>
        <Boton titulo="Cambiar clave" icono="lock" onPress={() => void enviar()} cargando={enviando} />
        <Boton titulo="Salir" variante="fantasma" icono="log-out" onPress={() => void salir()} />
      </ScrollView>
    </KeyboardAvoidingView>
  );
}
