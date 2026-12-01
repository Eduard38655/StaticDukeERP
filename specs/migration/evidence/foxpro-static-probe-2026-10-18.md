# Recuperación estática FoxPro: resultado y límite

Fecha: 2026-10-18. Objetivo: recuperar las reglas de formularios ausentes en los SP de guardado. Resultado: no se recuperaron módulos ni fórmulas. [Salida reproducida](foxpro-static-probe-2026-10-18.json).

Artefacto: `C:\Sistema_SPS\duke4.exe`, PE32 x86, 42 164 068 bytes; SHA256 `ca2a15859c8673517ad3acc12706ce9f2e61a2df3c95c38dca7cd6ec997a5763`, igual al inventario REA previo.

Tras los límites REA documentados en el índice, se probó la vía específica VFP con [FoxLift](https://github.com/foxlift/foxlift), versión 0.9.3, commit `b6e14406db5dcdf024e3b869a64d99c9caeb1747`, Python 3.14.3. Se revisaron CLI, lector y clasificador antes de usarlos. La herramienta permanece en una carpeta temporal fuera del producto; no se añadió dependencia ni código suyo al ERP.

Operación efectivamente realizada desde esa revisión:

```powershell
python -m foxlift inspect C:/Sistema_SPS/duke4.exe --json
```

Además se leyeron los bytes con Python y se invocaron `appcontainer.pe_raw_end(payload)` y `appcontainer.load(payload, path=...)`, capturando el error sin extraer archivos. La reproducción requiere la revisión y el hash indicados.

- **Confirmado:** cero firmas reconocidas, cero módulos analizados y cero sentencias recuperadas.
- **Confirmado:** fin de secciones PE en 10240; base APP derivada por el lector en `0x30cc` (12492), bytes `fe f2 ee 77 70 a6 bd 53 0e`. El lector rechaza esa cabecera como no soportada.
- **Confirmado sobre la herramienta:** `extract.payload_kind` clasifica `fe f2 ee` como cifrado y su README excluye aplicaciones protegidas/cifradas. No se invocó extracción ni oracle.
- **Inferido:** contenido candidato protegido/cifrado o una variante no soportada. No se determinó algoritmo ni se demostró que las tres apariciones del prefijo sean tres módulos válidos.
- **Pendiente:** fuentes originales (`SCX/SCT`, `VCX/VCT`, `PRG/PJX`, según corresponda) o un artefacto inspeccionable del propietario. No presentar este resultado como una descompilación exitosa.

Análisis exclusivamente estático y local: no se lanzó el ejecutable original, no se autenticó en legacy, no se accedió a SQL y no se alteró el artefacto. Las reglas de precio, impuestos, descuentos, unidades, flete/costo, redondeo y construcción de nuevos cierres siguen sin demostrarse. Los SP reciben varios resultados ya calculados; el contrato de persistencia no determina por sí mismo la regla del formulario.
