import { Stack } from "expo-router";
import { StatusBar } from "expo-status-bar";
import { ActivityIndicator, View } from "react-native";
import { SesionProvider, useSesion } from "@/sesion/SesionContext";
import { colores } from "@/tema";

function Navegacion() {
  const { cargando, sesion } = useSesion();

  if (cargando) {
    return (
      <View style={{ flex: 1, alignItems: "center", justifyContent: "center", backgroundColor: colores.fondo }}>
        <ActivityIndicator size="large" color={colores.primario} />
      </View>
    );
  }

  const conSesion = sesion !== null;
  const debeCambiarClave = sesion?.mustChangePassword === true;

  return (
    <Stack
      screenOptions={{
        headerStyle: { backgroundColor: colores.tarjeta },
        headerTintColor: colores.primario,
        headerTitleStyle: { color: colores.texto, fontWeight: "700" },
        headerShadowVisible: false,
        contentStyle: { backgroundColor: colores.fondo },
      }}
    >
      <Stack.Protected guard={!conSesion}>
        <Stack.Screen name="login" options={{ headerShown: false }} />
      </Stack.Protected>
      <Stack.Protected guard={conSesion && debeCambiarClave}>
        <Stack.Screen name="cambiar-clave" options={{ title: "Cambiar clave", headerBackVisible: false }} />
      </Stack.Protected>
      <Stack.Protected guard={conSesion && !debeCambiarClave}>
        <Stack.Screen name="index" options={{ title: "Pre-facturas" }} />
        <Stack.Screen name="prefactura/[numero]" options={{ title: "Pre-factura" }} />
      </Stack.Protected>
    </Stack>
  );
}

export default function RootLayout() {
  return (
    <SesionProvider>
      <StatusBar style="dark" />
      <Navegacion />
    </SesionProvider>
  );
}
