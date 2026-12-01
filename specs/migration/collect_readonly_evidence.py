"""Read-only metadata collector. Never executes legacy code or business procedures.

Run after consulting MCPConnectionSql. Uses Windows integrated authentication;
no connection string, password, customer rows or configuration values are saved.
Writes evidence files only under this script's evidence directory.
"""

import hashlib
import json
import re
import subprocess
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path

OUTPUT = Path(__file__).resolve().parent / 'evidence'
LEGACY = Path(r'C:\Sistema_SPS')
DATABASES = ('duke', 'duke2', 'duke_comun')


def query(database, select):
    # This collector only accepts literal catalog SELECT queries defined below.
    if not select.lstrip().upper().startswith('SELECT '):
        raise ValueError('Only a SELECT is allowed')
    result = subprocess.run(
        ['sqlcmd', '-S', 'L', '-E', '-C', '-d', database, '-b',
         '-y', '0', '-w', '65535', '-f', '65001', '-Q', 'SET NOCOUNT ON; ' + select],
        capture_output=True, check=True,
    )
    # SQL Server chunks FOR JSON output into rows, including inside JSON strings.
    payload = ''.join(result.stdout.decode('utf-8', errors='strict').splitlines())
    return json.loads(payload.strip() or '[]')


def save(name, value):
    OUTPUT.mkdir(parents=True, exist_ok=True)
    (OUTPUT / name).write_text(json.dumps(value, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')


def main():
    inventory = []
    candidates = []
    for path in sorted(LEGACY.rglob('*')):
        if not path.is_file():
            continue
        row = {'path': str(path.relative_to(LEGACY)), 'bytes': path.stat().st_size}
        if path.suffix.lower() in {'.exe', '.dll', '.prg', '.app', '.frx', '.frt'}:
            row['sha256'] = hashlib.sha256(path.read_bytes()).hexdigest()
        inventory.append(row)
    binary = (LEGACY / 'duke4.exe').read_bytes()
    # Allowlisted identifier candidates only, with exact offsets. String presence
    # does not prove a screen is reachable or that a procedure executes.
    pattern = rb'(?i)\b(?:[a-z][a-z0-9_]{2,100}\.(?:scx|vcx|prg|mpr|frx)|(?:pa_|fun_|invpro|invcon|invrep|invman|cxcpro|cxccon|cxcrep|cxppro|cxpcon|cxprep|conpro|concon|conrep|banpro|bancon|banrep|nompro|nomcon|nomrep|vehpro|vehcon|vehrep|genmen)[a-z][a-z0-9_]{3,100})\b'
    for match in re.finditer(pattern, binary):
        candidates.append({'offset': match.start(), 'identifier': match.group().decode('ascii')})
    save('legacy-files.json', {'collected_utc': datetime.now(timezone.utc).isoformat(),
        'root': str(LEGACY), 'files': inventory,
        'extensions': dict(Counter(Path(x['path']).suffix.lower() for x in inventory)),
        'duke4_identifier_candidates': candidates,
        'limitations': ['Ordinary Python byte-string scan, not REA decompilation.',
            'Embedded identifier presence does not establish reachability or runtime use.',
            'File contents, configuration values, logs and business rows are not exported.']})
    for database in DATABASES:
        objects = query(database, "SELECT s.name AS schema_name,o.name,o.type_desc,o.modify_date, OBJECTPROPERTY(o.object_id,'IsEncrypted') AS encrypted FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id WHERE o.is_ms_shipped=0 ORDER BY o.type,o.name FOR JSON PATH")
        columns = query(database, 'SELECT s.name AS schema_name,t.name AS table_name,c.column_id,c.name,ty.name AS type_name,c.max_length,c.precision,c.scale,c.is_nullable,c.is_identity,dc.definition AS default_definition FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id JOIN sys.columns c ON c.object_id=t.object_id JOIN sys.types ty ON ty.user_type_id=c.user_type_id LEFT JOIN sys.default_constraints dc ON dc.object_id=c.default_object_id ORDER BY t.name,c.column_id FOR JSON PATH')
        relations = query(database, 'SELECT fk.name,OBJECT_NAME(fk.parent_object_id) AS parent_table, COL_NAME(fkc.parent_object_id,fkc.parent_column_id) AS parent_column,OBJECT_NAME(fk.referenced_object_id) AS referenced_table,COL_NAME(fkc.referenced_object_id,fkc.referenced_column_id) AS referenced_column FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fk.object_id=fkc.constraint_object_id FOR JSON PATH')
        indexes = query(database, 'SELECT t.name AS table_name,i.name,i.is_primary_key,i.is_unique,i.type_desc,c.name AS column_name,ic.key_ordinal FROM sys.tables t JOIN sys.indexes i ON i.object_id=t.object_id JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id ORDER BY t.name,i.name,ic.key_ordinal FOR JSON PATH')
        checks = query(database, 'SELECT OBJECT_NAME(parent_object_id) AS table_name,name,definition,is_disabled,is_not_trusted FROM sys.check_constraints FOR JSON PATH')
        deps = query(database, 'SELECT OBJECT_SCHEMA_NAME(referencing_id) AS schema_name,OBJECT_NAME(referencing_id) AS source,referenced_server_name,referenced_database_name,referenced_schema_name,referenced_entity_name,is_ambiguous FROM sys.sql_expression_dependencies ORDER BY source,referenced_entity_name FOR JSON PATH')
        identity = query(database, "SELECT DB_NAME() AS database_name,CAST(SERVERPROPERTY('MachineName') AS nvarchar(128)) AS machine_name,CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) AS server_name,CONNECTIONPROPERTY('local_net_address') AS address,CONNECTIONPROPERTY('local_tcp_port') AS port,CONVERT(varchar(30),SERVERPROPERTY('ProductVersion')) AS version FOR JSON PATH")
        save(database + '-catalog.json', {'collected_utc': datetime.now(timezone.utc).isoformat(), 'source': 'sqlcmd Windows integrated read-only catalog SELECTs after MCP discovery', 'identity': identity, 'counts': dict(Counter(x['type_desc'] for x in objects)), 'objects': objects, 'columns': columns, 'relations': relations, 'indexes': indexes, 'checks': checks, 'dependencies': deps})
        print(database, dict(Counter(x['type_desc'] for x in objects)))
    names = "'pa_inv_pedidos','pa_inv_cotizaciones','pa_inv_pedidos_cancelacion','pa_inv_cotizaciones_cancelacion','pa_gen_genera_secuencia','fun_gen_obtener_estatus_periodo_contable','pa_gen_auditoria_cancelacion'"
    definitions = query('duke', 'SELECT s.name AS schema_name,o.name,o.type_desc,m.definition FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id LEFT JOIN sys.sql_modules m ON m.object_id=o.object_id WHERE o.name IN (' + names + ') ORDER BY o.name FOR JSON PATH')
    save('duke-order-quote-definitions.json', definitions)
    programs = query('duke', 'SELECT numreg,desreg,nommen,numfil,tipreg,modreg,nompro,ordreg FROM dbo.invdbfprogramas ORDER BY modreg,nommen,ordreg,numreg FOR JSON PATH')
    save('legacy-configured-processes.json', {'source': 'Read-only configuration dictionary, not observed screen execution', 'programs': programs})
    print('Legacy files:', len(inventory), 'identifier candidates:', len(candidates))
    print('Configured processes:', len(programs))


if __name__ == '__main__':
    main()
