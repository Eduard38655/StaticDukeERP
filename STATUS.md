# STATUS

Última actualización: 2026-12-01. Este archivo se **reescribe** en cada sesión; el historial va en `CHANGELOG.md`.

## Ahora

- La aplicación Web estática conserva el diseño y los módulos actuales. Usa datos ficticios basados en contratos Zod y guarda cambios en `localStorage`.
- Acceso de demostración: correo y contraseña `example@gmail.com`; la sesión y los permisos son locales, no protegen datos reales.
- Los `appsettings` no contienen cadenas de conexión. La demo no consume API ni bases de datos; el código backend se conserva.
- El intento de commit falló porque no había cambios preparados. El mensaje enumera `DukeERP/` como carpeta no rastreada; el directorio de trabajo actual ya contiene su propio `.git`. El panel Source Control de VS Code, en esta sesión, indica que Git for Windows no está disponible.

## Próximo

1. Confirmar que Git for Windows esté instalado y detectado por VS Code.
2. Abrir el repositorio correcto y revisar los cambios concretos antes de preparar archivos; no agregar a ciegas `DukeERP/` desde el repositorio padre porque contiene otro `.git`.
3. Revisar la demostración con el usuario y ajustar datos ficticios o comportamiento si lo solicita.
4. Rotar cualquier credencial retirada de la configuración si sigue activa; comprobar el historial antes de considerar que la limpieza actual la eliminó.

## Decisiones vigentes

- Mantener el backend como código, pero dejar la demostración Web sin conexión a API ni bases de datos.
- No preparar ni confirmar `DukeERP/` desde el repositorio padre: primero hay que determinar qué archivos se quieren incluir y usar el repositorio anidado correcto.
- No se modificó el esquema de bases de datos ni se hicieron conexiones o escrituras.

## Dudas abiertas

- Está pendiente determinar si el intento de commit debía hacerse en el repositorio anidado `DukeERP` o si se pretendía añadir deliberadamente ese proyecto al repositorio padre.
- Git no pudo ejecutarse desde el entorno de esta sesión; queda pendiente verificar instalación/detección de Git en VS Code.
- Los datos son sintéticos y genéricos; queda pendiente definir si el usuario quiere fixtures ficticios más específicos para la demostración.
- Las credenciales eliminadas de los archivos actuales podrían seguir presentes en el historial Git; la rotación depende de confirmar que continúan vigentes.
