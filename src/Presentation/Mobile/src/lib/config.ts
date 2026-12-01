import AsyncStorage from "@react-native-async-storage/async-storage";
import Constants from "expo-constants";

const CLAVE_SERVIDOR = "duke.servidor";
const CLAVE_USUARIO = "duke.usuario";
const PUERTO_API = 5030;

export function normalizarServidor(valor: string): string {
  const limpio = valor.trim().replace(/\/+$/, "");
  if (!limpio) return "";
  return /^https?:\/\//i.test(limpio) ? limpio : `http://${limpio}`;
}

// En desarrollo la API corre en la misma PC que Metro: se toma la IP con la que
// Expo Go se conectó al bundler y se apunta al puerto de la API.
function servidorPorDefecto(): string {
  const desdeEntorno = process.env.EXPO_PUBLIC_API_URL;
  if (desdeEntorno) return normalizarServidor(desdeEntorno);
  const hostUri = Constants.expoConfig?.hostUri;
  const host = hostUri?.split(":")[0];
  return host ? `http://${host}:${PUERTO_API}` : `http://10.0.2.2:${PUERTO_API}`;
}

async function leer(clave: string): Promise<string | null> {
  try { return await AsyncStorage.getItem(clave); } catch { return null; }
}

async function escribir(clave: string, valor: string): Promise<void> {
  try { await AsyncStorage.setItem(clave, valor); } catch { /* Solo es una preferencia local. */ }
}

export async function cargarServidor(): Promise<string> {
  return normalizarServidor(await leer(CLAVE_SERVIDOR) ?? "") || servidorPorDefecto();
}

export const guardarServidor = (servidor: string) => escribir(CLAVE_SERVIDOR, normalizarServidor(servidor));
export const cargarUltimoUsuario = async () => await leer(CLAVE_USUARIO) ?? "";
export const guardarUltimoUsuario = (usuario: string) => escribir(CLAVE_USUARIO, usuario.trim());
