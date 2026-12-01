"""Matriz de procesos legacy -> API/web con estado de migración al 2026-11-05 (ola 1 + ola 2).

Análisis estático puro: no abre SQL ni ejecuta la aplicación. Fuentes:
- evidence/legacy-configured-processes.json: 166 programas configurados (dbo.invdbfprogramas).
- src/Presentation/Api/DukeERP.Api/Controllers/*.cs: atributos [RequireAccess(<código>, ..., AlternativeCodes = ...)].
- src/Presentation/Web/src/modules/security/access.ts y routes/*.ts: mapas ruta -> códigos, mapas de
  impresión ruta -> código y funciones con literales de código.
- Specs de specs/ y specs/migration/ (leídas a mano): su conclusión se codifica en GRUPOS y AJUSTES.

Regla por defecto: API y web con el código -> COMPLETO; solo uno de los dos -> PARCIAL; ninguno -> FALTA.
Los ajustes manuales (AJUSTES) prevalecen y llevan su motivo. Salida: legacy-process-web-matrix.csv (UTF-8 con BOM).
"""

import csv
import json
import re
from pathlib import Path

BASE = Path(__file__).resolve().parent
ROOT = BASE.parents[1]
CONTROLLERS = ROOT / 'src/Presentation/Api/DukeERP.Api/Controllers'
SECURITY = ROOT / 'src/Presentation/Web/src/modules/security'
FECHA_COL = 'estado_2026_11_05'
EN_CURSO = ' (en curso ola 2)'

# ---------------------------------------------------------------------------------------------
# API: [RequireAccess(...)] con código literal o constante, y AlternativeCodes en forma [a, b] o new[] { a, b }.
# ---------------------------------------------------------------------------------------------


def _attribute_bodies(text):
    """Devuelve el contenido entre paréntesis de cada [RequireAccess(...)] (admite varias líneas)."""
    for match in re.finditer(r'\[RequireAccess\(', text):
        depth, i = 1, match.end()
        while i < len(text) and depth:
            depth += {'(': 1, ')': -1}.get(text[i], 0)
            i += 1
        yield text[match.end():i - 1]


def _resolve(token, constants):
    token = token.strip()
    if re.fullmatch(r'-?\d+', token):
        return int(token)
    return constants.get(token)


def scan_controllers():
    codes = {}
    for path in sorted(CONTROLLERS.glob('*.cs')):
        text = path.read_text(encoding='utf-8-sig')
        constants = {name: int(value) for name, value in
                     re.findall(r'const\s+int\s+(\w+)\s*=\s*(-?\d+)\s*;', text)}
        for body in _attribute_bodies(text):
            found = []
            first = body.split(',')[0]
            if '=' not in first:
                found.append(_resolve(first, constants))
            alt = re.search(r'AlternativeCodes\s*=\s*(?:new\s*(?:int)?\s*\[\s*\]\s*)?[\[{]([^\]}]*)[\]}]', body)
            if alt:
                found += [_resolve(token, constants) for token in alt.group(1).split(',') if token.strip()]
            for code in found:
                if code is not None:
                    codes.setdefault(code, set()).add(path.stem)
    return codes


# ---------------------------------------------------------------------------------------------
# Web: rutas -> códigos.
# ---------------------------------------------------------------------------------------------

QUOTE = r'["\']'
REGEX_LITERAL = re.compile(r'/\^(?:\\.|\[[^\]\n]*\]|[^/\\\[\n])*\$/')


def _numbers(fragment):
    """Enteros del fragmento, excluyendo índices como match[1]."""
    values = []
    for match in re.finditer(r'(\w)?\[(-?\d+)\]|(-?\d+)', fragment):
        if match.group(2) is not None:
            if match.group(1):          # acceso por índice: identificador[2]
                continue
            values.append(int(match.group(2)))
        else:
            start = match.start(3)
            if start and (fragment[start - 1].isalnum() or fragment[start - 1] in '_.'):
                continue
            values.append(int(match.group(3)))
    return values


def _containers(text):
    """Constantes exportadas: arreglos de números y objetos cuyos valores son arreglos de números."""
    result = {}
    for name, body in re.findall(r'const\s+(\w+)\s*(?::[^=]+)?=\s*\[([\d,\s-]*)\]', text):
        result[name] = _numbers(body)
    for name, body in re.findall(r'const\s+(\w+)\s*=\s*\{([^{}]*)\}', text):
        nums = _numbers(re.sub(r'\w+\s*:', ' ', body))
        if nums and re.search(r'\[', body):
            result[name] = nums
    return result


def _humanize(regex):
    route = regex.strip('/').lstrip('^').rstrip('$').replace('\\/', '/')
    route = route.replace('([^/]+)', ':id').replace('[^/]+', ':id')
    route = route.replace('([a-z-]+)', ':slug').replace('[a-z-]+', ':slug')
    route = re.sub(r'\((/\w+)\)\?', r'[\1]', route)
    return route


def scan_web():
    files = [SECURITY / 'access.ts'] + sorted((SECURITY / 'routes').glob('*.ts'))
    texts = {path: path.read_text(encoding='utf-8-sig') for path in files}
    containers = {}
    for text in texts.values():
        containers.update(_containers(text))
    routes = {}

    def add(route, values):
        for code in values:
            routes.setdefault(code, set()).add(route)

    def codes_in(fragment):
        values = _numbers(re.sub(REGEX_LITERAL, ' ', fragment))
        for name in re.findall(r'\b([A-Za-z_]\w*)\b', fragment):
            if name in containers:
                values += containers[name]
        return values

    for text in texts.values():
        # 1) "ruta": [códigos] (también con identificadores dentro o como valor).
        for route, body in re.findall(QUOTE + r'(/[^"\'\n]*)' + QUOTE + r'\s*:\s*\[([^\]\n]*)\]', text):
            add(route, codes_in(body))
        # 2) "ruta": 652 (mapas de impresión) y "ruta": identificador.
        for route, value in re.findall(QUOTE + r'(/[^"\'\n]*)' + QUOTE + r'\s*:\s*(-?\d+|[A-Za-z_]\w*)\s*[,}\n]', text):
            add(route, [int(value)] if re.fullmatch(r'-?\d+', value) else containers.get(value, []))
        # 3) Rutas compuestas: const base = "/x" + objeto "slug": { process: N, consult: M }.
        base = re.search(r'const\s+base\s*=\s*' + QUOTE + r'(/[^"\']+)' + QUOTE, text)
        if base:
            every = []
            for slug, body in re.findall(QUOTE + r'([a-z][\w-]*)' + QUOTE + r'\s*:\s*\{([^{}]*)\}', text):
                nums = _numbers(re.sub(r'\w+\s*:', ' ', body))
                add(base.group(1) + '/' + slug, nums)
                add(base.group(1) + '/' + slug + '/:numero[/imprimir]', nums)
                every += nums
            add(base.group(1), every)
        # 4) Comparaciones clean === "/ruta" / path... === "/ruta": números e identificadores del bloque.
        for match in re.finditer(r'===\s*' + QUOTE + r'(/[^"\']+)' + QUOTE, text):
            # El bloque termina en el primer ';' (return de una línea o return multilínea del if).
            end = text.find(';', match.end())
            add(match.group(1), codes_in(text[match.end(): end if end > 0 else len(text)]))
        # 5) Patrones regex en funciones de acceso: literales de código hasta el siguiente patrón.
        literals = list(REGEX_LITERAL.finditer(text))
        for index, match in enumerate(literals):
            limit = literals[index + 1].start() if index + 1 < len(literals) else len(text)
            stop = text.find('\n}\n', match.end())
            segment = text[match.end(): min(limit, stop if stop > 0 else limit)]
            route = _humanize(match.group(0))
            alternation = re.search(r'\(([a-z-]+(?:\|[a-z-]+)+)\)', route)
            pairs = dict((k, int(v)) for k, v in re.findall(r'([a-z-]+)\s*:\s*(\d+)', segment))
            if alternation and all(name in pairs for name in alternation.group(1).split('|')):
                for name in alternation.group(1).split('|'):
                    add(route.replace(alternation.group(0), name), [pairs[name]])
            else:
                add(route, codes_in(segment))
    return routes


def scan_access_components():
    """Respaldo: <Access code={N}> en componentes web (pestañas sin ruta propia, p. ej. tipos de tarjeta en /bancos)."""
    web_root = ROOT / 'src/Presentation/Web/src'
    found = {}
    for path in sorted(web_root.rglob('*.tsx')):
        if '.test.' in path.name:
            continue
        for code in re.findall(r'<Access\s+code=\{(-?\d+)\}', path.read_text(encoding='utf-8-sig')):
            found.setdefault(int(code), set()).add('<Access> ' + path.relative_to(web_root).as_posix())
    return found


# ---------------------------------------------------------------------------------------------
# Decisiones de estado (lectura de specs y QA de 2026-11-05).
# ---------------------------------------------------------------------------------------------

M = 'migration/'
QA_OLA1 = 'QA real ejecutada 2026-11-05'
# Grupos: códigos -> (specs, nota de cobertura por defecto).
GRUPOS = [
    ({1, 2, 3, 4}, '05-catalogo-productos.md', 'API+web; mantenimiento existente previo a ola 1'),
    ({5, 6, 16, 17, 18, 40, 41, 42, 43, 44, 65, 700, 704, 705, 707, 708},
     M + 'catalogos-utilitarios-spec.md', 'API+web; ' + QA_OLA1),
    ({66, 67}, M + 'catalogos-utilitarios-spec.md', ''),
    ({701, 702, 703}, M + 'catalogos-utilitarios-spec.md', ''),
    ({120, 125}, '15-vehiculos-taller.md; ' + M + 'contabilidad-vehiculos-spec.md',
     'API+web /vehiculos; historial de uso y alertas de mantenimiento (ola 2)'),
    ({121, 122, 123}, '15-vehiculos-taller.md; ' + M + 'catalogos-utilitarios-spec.md',
     'API+web (pestañas de /vehiculos); ' + QA_OLA1),
    ({126, 127, 128, 129}, '15-vehiculos-taller.md', 'API+web; catálogo existente'),
    ({7, 100}, '12d-facturacion-general.md; ' + M + 'inventario-procesos-spec.md', 'API+web; anulación con ' + QA_OLA1),
    ({8, 115}, '12a-devoluciones-ventas.md', 'API+web; flujo existente (SPEC 12a)'),
    ({9, 34}, '18-ajustes-inventario.md; ' + M + 'inventario-procesos-spec.md',
     'API+web; anulación con SP tal cual (no revierte existencia, defecto heredado); ' + QA_OLA1),
    ({10, 35}, M + 'orders-quotes-spec.md', 'API+web; alta/modificación/anulación/impresión (fase 1A)'),
    ({11, 116}, '12b-pedidos.md; ' + M + 'orders-quotes-spec.md', 'API+web; alta/modificación/anulación/impresión (fase 1A)'),
    ({12, 102}, M + 'inventario-procesos-spec.md; ' + M + 'procurement-workflows-spec.md', 'API+web; ' + QA_OLA1),
    ({13, 37, 14, 38, 36, 111}, M + 'inventario-procesos-spec.md', 'API+web; ' + QA_OLA1),
    ({15}, M + 'inventario-procesos-spec.md; ' + M + 'opening-reference-spec.md',
     'API+web; regla de cierre inferida; ' + QA_OLA1),
    ({101}, M + 'inventario-procesos-spec.md; ' + M + 'cash-cancellation-spec.md', ''),
    ({105}, M + 'inventario-procesos-spec.md', ''),
    (set(range(19, 34)) - {32}, M + 'inventario-reportes-spec.md',
     'solo consulta/impresión (reporte); QA real de lectura 27/27; QA visual pendiente'),
    ({39}, '08-clientes-cuentas-por-cobrar.md', 'API+web; mantenimiento existente'),
    ({45, 46, 47, 48, 49, 104, 106, 59, 60, 61, 62, 63, 109, 110}, M + 'cxc-procesos-spec.md', 'API+web; ' + QA_OLA1),
    ({50, 51, 52, 53, 54, 55, 56, 57, 107, 108, 118}, M + 'cxc-reports-spec.md',
     'solo consulta (reporte); cuadre real de lectura en duke'),
    ({64}, '09-proveedores-cuentas-por-pagar.md', 'API+web; mantenimiento existente'),
    ({68, 69, 70, 71, 79, 80, 81, 82, 119, 73, 74, 75, 76}, M + 'cxp-bancos-spec.md', 'API+web; ' + QA_OLA1),
    ({72}, M + 'cxp-bancos-spec.md; 07-caja-chica-gastos-menores.md', ''),
    ({400, 401, 402, 403}, '06-bancos-tesoreria.md', 'API+web (/bancos); mantenimiento existente'),
    ({425, 426, 427, 428, 429, 451, 452, 475, 476, 477, 478}, M + 'cxp-bancos-spec.md', 'API+web; ' + QA_OLA1),
    ({500, 501, 502, 503, 504, 505, 525, 526, 527, 528, 529, 550, 551, 575, 576}, M + 'nomina-spec.md',
     'API+web; ' + QA_OLA1 + ' (66/66)'),
    ({600, 601, 602, 626, 629, 630, 631, 632, 653, 654, 655}, M + 'contabilidad-fiscal-spec.md', 'API+web; ' + QA_OLA1),
    ({633}, M + 'contabilidad-vehiculos-spec.md; ' + M + 'contabilidad-fiscal-spec.md', ''),
    ({652}, M + 'contabilidad-fiscal-spec.md; ' + M + 'contabilidad-vehiculos-spec.md',
     'API+web; ' + QA_OLA1 + '; estados financieros nuevos bajo 652 (ola 2)'),
    ({651, 676}, M + 'accounting-read-spec.md', 'API+web; consulta/impresión validada (2026-10-23)'),
    ({800, 825, 826, 827, 850, 851, 852, 853, 875, 876, 877},
     M + 'contabilidad-fiscal-spec.md; 13-cumplimiento-fiscal-ncf-encf.md', 'API+web; ' + QA_OLA1 + '; nada enviado a DGII'),
]

# Ajustes manuales: código -> (estado, nota). Sustituyen la detección genérica.
AJUSTES = {
    # Utilitarios excluidos por decisión del usuario (catalogos-utilitarios-spec.md §1).
    701: ('EXCLUIDO', 'excluido por el usuario (Configurar impresoras)'),
    702: ('EXCLUIDO', 'excluido por el usuario (Agenda telefónica)'),
    703: ('EXCLUIDO', 'excluido por el usuario (Backup)'),
    # Parciales con evidencia en specs.
    7: ('PARCIAL', 'API+web factura general y anulación; falta modificar factura y convertir pedido/cotización/conduce '
                   '(pa_inv_factura MODIFICAR sin especificar)'),
    105: ('PARCIAL', 'solo consulta de pendientes; el cierre lo hace el cuadre (único SP que marca faccer); '
                     'invdbfventas.cerrado nunca se escribe'),
    66: ('PARCIAL', 'API desbloqueada sin pantalla web propia; defecto nulo=3 y código manual en CxpQueries'),
    67: ('PARCIAL', 'API desbloqueada sin pantalla web propia; defecto nulo=3 y código manual en CxpQueries'),
    # Completos con salvedades relevantes.
    101: ('COMPLETO', 'API+web; QA real 2026-11-05 solo de lectura (vista previa): no ejecutar un cuadre real hasta '
                      'decidir el corte (faccer=0 en todo el histórico)'),
    72: ('COMPLETO', 'API+web; ' + QA_OLA1 + '; procesar gastos menores a registro NCF (pa_caj_procesar_gastos_menores) '
                     'no expuesto'),
    68: ('COMPLETO', 'API+web; ' + QA_OLA1 + '; cancelación bloqueada por defecto D1 del SP (requiere decisión)'),
    36: ('COMPLETO', 'API+web; ' + QA_OLA1 + '; la anulación falla siempre por defecto del SP'),
    104: ('COMPLETO', 'API+web; ' + QA_OLA1 + '; la anulación falla por defecto heredado del SP (@idingreso)'),
    526: ('COMPLETO', 'API+web; ' + QA_OLA1 + '; sin anulación (no existe SP)'),
    527: ('COMPLETO', 'API+web; ' + QA_OLA1 + '; sin anulación (no existe SP)'),
    528: ('COMPLETO', 'API+web; ' + QA_OLA1 + '; defecto heredado crítico en balemp: no habilitar en producción sin decisión'),
    529: ('COMPLETO', 'API+web; ' + QA_OLA1 + '; solo mantenimiento (ISR se digita por empleado)'),
    704: ('COMPLETO', 'API+web; ' + QA_OLA1 + '; márgenes no se recalculan (pendiente de regla)'),
    705: ('COMPLETO', 'API+web; ' + QA_OLA1 + '; registrar tasas manuales en gendbftasa_dolar por confirmar'),
    827: ('COMPLETO', 'API+web; ' + QA_OLA1 + '; regenerar un 608 existente bloqueado (defecto pa_ncf_608)'),
    10: ('COMPLETO', 'API+web; alta/modificación/anulación/impresión (fase 1A); conversiones y precios especiales (1B) '
                     'pendientes'),
    11: ('COMPLETO', 'API+web; alta/modificación/anulación/impresión (fase 1A); conversión a factura pendiente (ver 7)'),
    # Ola 2 (contabilidad y vehículos, este grupo; spec migration/contabilidad-vehiculos-spec.md).
    633: ('COMPLETO', 'posteo VE/CP/IG/DV; otras clases bloqueadas (registran asiento en su propio SP); '
                      'vista previa + pa_con_registros (ola 2)'),
}

# Ola 2 (este grupo): controladores ya presentes en esta rama; se mantienen por si se regenera desde otra rama.
API_OLA2 = {
    633: ['AccountingPostingController'],
    652: ['FinancialStatementsController'],
    120: ['VehicleServiceController'],
    125: ['VehicleServiceController'],
}
WEB_OLA2 = {633: ['/contabilidad'], 652: ['/contabilidad'], 120: ['/vehiculos'], 125: ['/vehiculos']}

# Piezas de la ola 2 en curso por OTROS agentes (coordinador, 2026-11-05): facturación (factura, consulta, cierre)
# y e-CF (secuencias/envío). Se marcan con el sufijo « (en curso ola 2)».
EN_CURSO_OLA2 = {7, 100, 105, 800}

# Ola 2 ya integrada por otros agentes (ramas worktree-agent-*): código -> (spec adicional, nota que se añade).
USUARIOS = 'usuarios del sistema /sistema/usuarios integrados en ola 2 (rama worktree-agent-a6cb1af18e0232125)'
RRHH = 'RR. HH. integrado en ola 2: vacaciones, licencias, salidas, regalía y cobros (rama worktree-agent-a142c5744933da171)'
INTEGRADOS_OLA2 = {
    16: (M + 'usuarios-seguridad-spec.md', USUARIOS),
    64: (M + 'usuarios-seguridad-spec.md', 'retenciones CxP desbloqueadas con 64 en ola 2 (rama worktree-agent-a6cb1af18e0232125)'),
    705: (M + 'usuarios-seguridad-spec.md', 'monedas de bancos desbloqueadas con 705 en ola 2 (rama worktree-agent-a6cb1af18e0232125)'),
    500: (M + 'rrhh-spec.md', RRHH), 525: (M + 'rrhh-spec.md', RRHH), 526: (M + 'rrhh-spec.md', RRHH),
    550: (M + 'rrhh-spec.md', RRHH), 551: (M + 'rrhh-spec.md', RRHH), 576: (M + 'rrhh-spec.md', RRHH),
}


def grupo(code):
    for codes, spec, note in GRUPOS:
        if code in codes:
            return spec, note
    return '', ''


def text_cell(value):
    # Las etiquetas de configuración son datos; evitar ejecución de fórmulas al abrir en Excel.
    return "'" + value if value and value[0] in '=+-@' else value


def main():
    programs = json.loads((BASE / 'evidence/legacy-configured-processes.json').read_text(encoding='utf-8'))['programs']
    api_codes = scan_controllers()
    web_codes = scan_web()
    for code, names in scan_access_components().items():
        if not web_codes.get(code):
            web_codes.setdefault(code, set()).update(names)
    for code, names in API_OLA2.items():
        api_codes.setdefault(code, set()).update(names)
    for code, names in WEB_OLA2.items():
        web_codes.setdefault(code, set()).update(names)

    modules = {1: 'Inventario/ventas/compras/catálogos', 2: 'Clientes/CxC', 3: 'Proveedores/CxP',
               4: 'Bancos', 5: 'Nómina', 6: 'Contabilidad', 7: 'Utilitarios', 8: 'Fiscal'}
    families = {1: 'dbo.invdbf*; Duke_Comun catalogues', 2: 'dbo.cxcdbf*; Duke_Comun customer catalogues',
                3: 'dbo.cxpdbf*', 4: 'dbo.bandbf*', 5: 'dbo.nomdbf*', 6: 'dbo.condbf*',
                7: 'dbo.gendbf*; utilities and audit procedures', 8: 'dbo.ncfdbf*; dbo.gendbfencf*'}

    counts = {}
    with (BASE / 'legacy-process-web-matrix.csv').open('w', encoding='utf-8-sig', newline='') as output:
        writer = csv.writer(output)
        writer.writerow(['legacy_code', 'module', 'menu', 'title', 'configured_program',
                         'legacy_evidence', 'sql_objects_or_candidates', 'sql_link_confidence',
                         'api_controller_static_references', 'web_route_static_references', 'coverage',
                         FECHA_COL, 'referencia_spec'])
        for program in programs:
            code = program['numreg']
            api = sorted(api_codes.get(code, []))
            web = sorted(web_codes.get(code, []))
            name = program['nompro'].strip()
            sql = families.get(program['modreg'], 'Pending')
            confidence = 'Verified family existence; exact process binding pending'
            evidence = 'dbo.invdbfprogramas numreg=' + str(code)
            for token, header, detail, procedure, report in [
                ('pedido', 'invdbfpedidos', 'invdbfdetpedidos', 'pa_inv_pedidos', 'invreppedidos001.FRX'),
                ('cotiza', 'invdbfcotizaciones', 'invdbfdetcotizaciones', 'pa_inv_cotizaciones', 'invrepcotizaciones001.FRX'),
            ]:
                if token in name.lower():
                    sql = '; '.join('dbo.' + item for item in [header, detail, procedure, procedure + '_cancelacion'])
                    confidence = 'SP/table links confirmed from definitions; configured program to SP inferred, runtime pending'
                    evidence += '; Reports/Inventario/' + report

            spec, note = grupo(code)
            if code in AJUSTES:
                estado, note = AJUSTES[code]
            elif api and web:
                estado = 'COMPLETO'
            elif api or web:
                estado = 'PARCIAL'
                note = ('solo API, sin ruta web' if api else 'solo ruta web, sin API') + ('; ' + note if note else '')
            else:
                estado = 'FALTA'
                note = 'sin API ni web'
            if not note:
                note = 'API+web' if api and web else 'sin evidencia en specs'
            if code in INTEGRADOS_OLA2:
                extra_spec, extra_note = INTEGRADOS_OLA2[code]
                spec = '; '.join(item for item in [spec, extra_spec] if item)
                note = f'{note}; {extra_note}'
            if code in EN_CURSO_OLA2:
                estado += EN_CURSO
            counts[estado] = counts.get(estado, 0) + 1
            writer.writerow([code, modules.get(program['modreg'], str(program['modreg'])), text_cell(program['nommen'].strip()),
                             text_cell(program['desreg'].strip()), text_cell(name), evidence, sql, confidence,
                             '; '.join(api), '; '.join(web), note, estado, spec])

    print('Filas:', len(programs), '| con API:', sum(bool(api_codes.get(p['numreg'])) for p in programs),
          '| con web:', sum(bool(web_codes.get(p['numreg'])) for p in programs))
    print('Estados:', dict(sorted(counts.items())))


if __name__ == '__main__':
    main()
