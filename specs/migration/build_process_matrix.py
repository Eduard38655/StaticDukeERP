"""Build static traceability from captured configuration and current source. No SQL."""

import csv
import json
import re
from pathlib import Path

BASE = Path(__file__).resolve().parent
ROOT = BASE.parents[1]
programs = json.loads((BASE / 'evidence/legacy-configured-processes.json').read_text(encoding='utf-8'))['programs']
controllers = {}
for path in (ROOT / 'src/Presentation/Api/DukeERP.Api/Controllers').glob('*.cs'):
    for code in set(re.findall(r'\[RequireAccess\((\d+),', path.read_text(encoding='utf-8-sig'))):
        controllers.setdefault(int(code), []).append(path.stem)
access = (ROOT / 'src/Presentation/Web/src/modules/security/access.ts').read_text(encoding='utf-8-sig')
routes = {}
for route, codes in re.findall(r'"(/[^"\n]+)": \[([\d, ]+)\]', access):
    for code in re.findall(r'\d+', codes):
        routes.setdefault(int(code), []).append(route)

modules = {1: 'Inventario/ventas/compras/catálogos', 2: 'Clientes/CxC', 3: 'Proveedores/CxP',
           4: 'Bancos', 5: 'Nómina', 6: 'Contabilidad', 7: 'Utilitarios', 8: 'Fiscal'}
families = {1: 'dbo.invdbf*; Duke_Comun catalogues', 2: 'dbo.cxcdbf*; Duke_Comun customer catalogues',
            3: 'dbo.cxpdbf*', 4: 'dbo.bandbf*', 5: 'dbo.nomdbf*', 6: 'dbo.condbf*',
            7: 'dbo.gendbf*; utilities and audit procedures', 8: 'dbo.ncfdbf*; dbo.gendbfencf*'}


def text_cell(value):
    # Configuration labels are data; prevent formula execution when opened in Excel.
    return "'" + value if value and value[0] in '=+-@' else value


with (BASE / 'legacy-process-web-matrix.csv').open('w', encoding='utf-8-sig', newline='') as output:
    writer = csv.writer(output)
    writer.writerow(['legacy_code', 'module', 'menu', 'title', 'configured_program',
                     'legacy_evidence', 'sql_objects_or_candidates', 'sql_link_confidence',
                     'api_controller_static_references', 'web_route_static_references', 'coverage'])
    for program in programs:
        code = program['numreg']
        api = controllers.get(code, [])
        web = routes.get(code, [])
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
        writer.writerow([code, modules.get(program['modreg'], str(program['modreg'])), text_cell(program['nommen'].strip()),
                         text_cell(program['desreg'].strip()), text_cell(name), evidence, sql, confidence,
                         '; '.join(api), '; '.join(sorted(set(web))),
                         'Static references; runtime/functional depth pending' if api or web else 'No static code match; investigate'])
print('Rows:', len(programs), 'API code matches:', sum(bool(controllers.get(p['numreg'])) for p in programs),
      'web code matches:', sum(bool(routes.get(p['numreg'])) for p in programs))
