import Feather from "@expo/vector-icons/Feather";
import { useEffect, useRef, useState } from "react";
import { KeyboardAvoidingView, Platform, Pressable, ScrollView, StyleSheet, Text, TextInput, View } from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import { Aviso, Boton, Campo } from "@/components/ui";
import { cargarUltimoUsuario } from "@/lib/config";
import { mensajeError } from "@/lib/http";
import { useSesion } from "@/sesion/SesionContext";
import { colores, radio, sombra } from "@/tema";

export default function Login() {
  const { entrar, servidor, cambiarServidor, avisoInicial } = useSesion();
  const [usuario, setUsuario] = useState("");
  const [clave, setClave] = useState("");
  const [verClave, setVerClave] = useState(false);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(avisoInicial);
  const [editandoServidor, setEditandoServidor] = useState(false);
  const [servidorTexto, setServidorTexto] = useState(servidor);
  const claveRef = useRef<TextInput>(null);

  useEffect(() => { void cargarUltimoUsuario().then((valor) => setUsuario((actual) => actual || valor)); }, []);
  useEffect(() => setServidorTexto(servidor), [servidor]);

  const enviar = async () => {
    if (enviando) return;
    if (!usuario.trim() || !clave) { setError("Escribe tu usuario y tu clave."); return; }
    setEnviando(true);
    setError(null);
    try {
      if (editandoServidor) await cambiarServidor(servidorTexto);
      await entrar(usuario, clave);
    } catch (razon) {
      setError(mensajeError(razon, "No se pudo iniciar sesión."));
      setClave("");
      setEnviando(false);
    }
  };

  const guardarServidor = async () => {
    await cambiarServidor(servidorTexto);
    setEditandoServidor(false);
    setError(null);
  };

  return (
    <SafeAreaView style={{ flex: 1, backgroundColor: colores.primario }} edges={["top"]}>
      <KeyboardAvoidingView style={{ flex: 1 }} behavior={Platform.OS === "ios" ? "padding" : "height"}>
        <ScrollView contentContainerStyle={estilos.scroll} keyboardShouldPersistTaps="handled" bounces={false}>
          <View style={estilos.marca}>
            <View style={estilos.logo}><Feather name="tool" size={30} color={colores.primario} /></View>
            <Text style={estilos.titulo}>DukeERP</Text>
            <Text style={estilos.subtitulo}>Pre-facturas de taller</Text>
          </View>

          <View style={estilos.panel}>
            <Text style={estilos.panelTitulo}>Iniciar sesión</Text>
            {error ? <Aviso tipo="error" mensaje={error} onCerrar={() => setError(null)} /> : null}
            <Campo
              etiqueta="Usuario"
              value={usuario}
              onChangeText={setUsuario}
              autoCapitalize="none"
              autoCorrect={false}
              autoComplete="username"
              textContentType="username"
              returnKeyType="next"
              onSubmitEditing={() => claveRef.current?.focus()}
              placeholder="Tu usuario de Duke"
            />
            <View>
              <Campo
                ref={claveRef}
                etiqueta="Clave"
                value={clave}
                onChangeText={setClave}
                secureTextEntry={!verClave}
                autoCapitalize="none"
                autoComplete="password"
                textContentType="password"
                returnKeyType="go"
                onSubmitEditing={() => void enviar()}
                placeholder="••••••••"
                style={{ paddingRight: 48 }}
              />
              <Pressable
                accessibilityRole="button"
                accessibilityLabel={verClave ? "Ocultar clave" : "Mostrar clave"}
                onPress={() => setVerClave((actual) => !actual)}
                hitSlop={10}
                style={estilos.ojo}
              >
                <Feather name={verClave ? "eye-off" : "eye"} size={20} color={colores.textoSuave} />
              </Pressable>
            </View>
            <Boton titulo="Entrar" icono="log-in" onPress={() => void enviar()} cargando={enviando} />

            <View style={estilos.servidor}>
              {editandoServidor ? (
                <View style={{ gap: 10 }}>
                  <Campo
                    etiqueta="Servidor de la API"
                    value={servidorTexto}
                    onChangeText={setServidorTexto}
                    autoCapitalize="none"
                    autoCorrect={false}
                    keyboardType="url"
                    placeholder="http://192.168.1.10:5030"
                    ayuda="La IP de la PC donde corre DukeERP.Api, con el puerto 5030."
                  />
                  <View style={{ flexDirection: "row", gap: 10 }}>
                    <Boton titulo="Cancelar" variante="secundario" compacto estilo={{ flex: 1 }}
                      onPress={() => { setServidorTexto(servidor); setEditandoServidor(false); }} />
                    <Boton titulo="Guardar" compacto estilo={{ flex: 1 }} onPress={() => void guardarServidor()} />
                  </View>
                </View>
              ) : (
                <Pressable onPress={() => setEditandoServidor(true)} style={estilos.servidorFila} accessibilityRole="button" accessibilityLabel="Cambiar servidor">
                  <Feather name="server" size={14} color={colores.textoSuave} />
                  <Text style={estilos.servidorTexto} numberOfLines={1}>{servidor}</Text>
                  <Text style={estilos.servidorAccion}>Cambiar</Text>
                </Pressable>
              )}
            </View>
          </View>
        </ScrollView>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const estilos = StyleSheet.create({
  scroll: { flexGrow: 1, justifyContent: "flex-end" },
  marca: { alignItems: "center", paddingTop: 48, paddingBottom: 32, gap: 6 },
  logo: { width: 64, height: 64, borderRadius: 20, backgroundColor: "#FFFFFF", alignItems: "center", justifyContent: "center", marginBottom: 8, ...sombra },
  titulo: { fontSize: 30, fontWeight: "800", color: "#FFFFFF", letterSpacing: -0.5 },
  subtitulo: { fontSize: 15, color: "rgba(255,255,255,0.8)" },
  panel: {
    backgroundColor: colores.fondo, borderTopLeftRadius: 28, borderTopRightRadius: 28,
    padding: 24, paddingBottom: 40, gap: 16, flexGrow: 1,
  },
  panelTitulo: { fontSize: 22, fontWeight: "800", color: colores.texto },
  ojo: { position: "absolute", right: 14, bottom: 14 },
  servidor: { marginTop: 8, borderTopWidth: 1, borderTopColor: colores.borde, paddingTop: 16 },
  servidorFila: { flexDirection: "row", alignItems: "center", gap: 8, padding: 4, borderRadius: radio.sm },
  servidorTexto: { flex: 1, fontSize: 13, color: colores.textoSuave },
  servidorAccion: { fontSize: 13, fontWeight: "700", color: colores.primario },
});
