# Accounting metadata only. Never execute business procedures or any SQL mutation.
# Uses the investigated local default instance matching MCP L; credentials stay in memory.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data
$accountingRepo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$accountingSettings = Get-Content -LiteralPath (Join-Path $accountingRepo 'src/Presentation/Api/DukeERP.Api/appsettings.Development.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$accountingBuilder = [System.Data.SqlClient.SqlConnectionStringBuilder]::new($accountingSettings.ConnectionStrings.Duke)
$accountingBuilder['Data Source'] = '.'
$accountingBuilder['Connect Timeout'] = 15
$accountingBuilder['Application Name'] = 'DukeERP Accounting ReadOnly Investigation'
$accountingEvidence = [ordered]@{
    checkedUtc = [DateTime]::UtcNow.ToString('o')
    source = 'Direct catalog SELECT after MCP verified L; Development SQL credentials only in memory'
    sqlReadOnly = $true
    databases = @()
}
foreach ($accountingDatabase in @('duke', 'duke2', 'duke_comun')) {
    $accountingBuilder['Initial Catalog'] = $accountingDatabase
    $accountingConnection = [System.Data.SqlClient.SqlConnection]::new($accountingBuilder.ConnectionString)
    try {
        $accountingConnection.Open()
        $accountingCommand = $accountingConnection.CreateCommand()
        $accountingCommand.CommandTimeout = 30
        $accountingCommand.CommandText = @'
SELECT CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) AS server_name,
       DB_NAME() AS database_name, CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128)) AS version,
       HAS_PERMS_BY_NAME(DB_NAME(),'DATABASE','VIEW DEFINITION') AS can_view_definition;
SELECT s.name AS schema_name,o.name,o.type_desc,OBJECTPROPERTY(o.object_id,'IsEncrypted') AS encrypted,
       o.create_date,o.modify_date,m.definition
FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id
LEFT JOIN sys.sql_modules m ON m.object_id=o.object_id
WHERE o.is_ms_shipped=0 AND o.type IN ('P','V','FN','IF','TF','TR')
 AND (o.name LIKE 'pa_con_%' OR o.name LIKE '%con_registros%' OR o.name LIKE '%con_diario%'
  OR o.name LIKE '%con_detalle%' OR o.name LIKE '%periodo_contable%'
  OR o.name LIKE '%cierre%fiscal%' OR o.name LIKE '%cierre%mes%'
  OR o.name IN ('pa_gen_genera_secuencia','pa_gen_auditoria_cancelacion')
  OR m.definition LIKE '%condbf%' OR m.definition LIKE '%pa_con_%'
  OR m.definition LIKE '%invdbfconfiguracioncuentas%' OR m.definition LIKE '%invdbfcuentas%')
ORDER BY s.name,o.name;
SELECT s.name AS schema_name,t.name AS table_name,c.column_id,c.name AS column_name,
       ty.name AS type_name,c.max_length,c.precision,c.scale,c.is_nullable,c.is_identity,
       dc.definition AS default_definition
FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id
JOIN sys.columns c ON c.object_id=t.object_id JOIN sys.types ty ON ty.user_type_id=c.user_type_id
LEFT JOIN sys.default_constraints dc ON dc.object_id=c.default_object_id
WHERE t.is_ms_shipped=0 ORDER BY s.name,t.name,c.column_id;
SELECT s.name AS schema_name,t.name AS table_name,i.name AS index_name,
       i.is_primary_key,i.is_unique,i.type_desc,ic.key_ordinal,ic.is_included_column,c.name AS column_name
FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id
JOIN sys.indexes i ON i.object_id=t.object_id
JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
WHERE t.is_ms_shipped=0 ORDER BY s.name,t.name,i.name,ic.key_ordinal;
SELECT fk.name,OBJECT_SCHEMA_NAME(fk.parent_object_id) AS source_schema,OBJECT_NAME(fk.parent_object_id) AS source_table,
       COL_NAME(fkc.parent_object_id,fkc.parent_column_id) AS source_column,
       OBJECT_SCHEMA_NAME(fk.referenced_object_id) AS target_schema,OBJECT_NAME(fk.referenced_object_id) AS target_table,
       COL_NAME(fkc.referenced_object_id,fkc.referenced_column_id) AS target_column,
       fk.delete_referential_action_desc,fk.update_referential_action_desc,fk.is_disabled,fk.is_not_trusted
FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id=fk.object_id;
SELECT OBJECT_SCHEMA_NAME(parent_object_id) AS schema_name,OBJECT_NAME(parent_object_id) AS table_name,
       name,definition,is_disabled,is_not_trusted FROM sys.check_constraints;
SELECT OBJECT_SCHEMA_NAME(referencing_id) AS source_schema,OBJECT_NAME(referencing_id) AS source_name,
       referenced_server_name,referenced_database_name,referenced_schema_name,referenced_entity_name,
       is_ambiguous FROM sys.sql_expression_dependencies ORDER BY source_schema,source_name,referenced_entity_name;
SELECT OBJECT_SCHEMA_NAME(p.object_id) AS schema_name,OBJECT_NAME(p.object_id) AS object_name,
       p.parameter_id,p.name,ty.name AS type_name,p.max_length,p.precision,p.scale,p.is_output
FROM sys.parameters p JOIN sys.types ty ON ty.user_type_id=p.user_type_id
JOIN sys.objects o ON o.object_id=p.object_id
LEFT JOIN sys.sql_modules m ON m.object_id=o.object_id
WHERE o.is_ms_shipped=0 AND (o.name LIKE 'pa_con_%' OR o.name LIKE '%periodo_contable%'
 OR o.name IN ('pa_gen_genera_secuencia','pa_gen_auditoria_cancelacion')
 OR m.definition LIKE '%condbf%' OR m.definition LIKE '%pa_con_%')
ORDER BY object_name,p.parameter_id;
SELECT OBJECT_SCHEMA_NAME(t.parent_id) AS parent_schema,OBJECT_NAME(t.parent_id) AS parent_name,
       t.name,t.is_disabled,t.is_instead_of_trigger,m.definition
FROM sys.triggers t LEFT JOIN sys.sql_modules m ON m.object_id=t.object_id;
'@
        $accountingReader = $accountingCommand.ExecuteReader()
        $accountingEntry = [ordered]@{ database = $accountingDatabase }
        foreach ($accountingSection in @('identity','modules','columns','indexes','relations','checks','dependencies','parameters','triggers')) {
            $accountingRows = @()
            while ($accountingReader.Read()) {
                $accountingRow = [ordered]@{}
                for ($accountingIndex = 0; $accountingIndex -lt $accountingReader.FieldCount; $accountingIndex++) {
                    $accountingCell = $accountingReader.GetValue($accountingIndex)
                    if ($accountingCell -is [DBNull]) { $accountingCell = $null }
                    if ($accountingCell -is [string]) {
                        $accountingCell = [regex]::Replace($accountingCell, '(?i)(Password|Pwd)\s*=\s*[^;''"\r\n]+', '$1=[REDACTED]')
                    }
                    $accountingRow[$accountingReader.GetName($accountingIndex)] = $accountingCell
                }
                $accountingRows += [pscustomobject]$accountingRow
            }
            $accountingEntry[$accountingSection] = $accountingRows
            $null = $accountingReader.NextResult()
        }
        $accountingReader.Close()
        if ($accountingEntry.identity.Count -ne 1 -or $accountingEntry.identity[0].server_name -ne 'L' -or $accountingEntry.identity[0].database_name -ne $accountingDatabase) {
            throw 'The direct SQL identity does not match MCP; evidence not exported.'
        }
        $accountingEvidence.databases += [pscustomobject]$accountingEntry
        [pscustomobject]@{ Database = $accountingDatabase; Modules = $accountingEntry.modules.Count; Columns = $accountingEntry.columns.Count; Triggers = $accountingEntry.triggers.Count; ViewDefinition = $accountingEntry.identity[0].can_view_definition }
    } catch {
        throw "Read-only accounting catalog collection failed for $accountingDatabase; no business procedures executed."
    } finally { $accountingConnection.Dispose() }
}
$accountingEvidence | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'evidence/accounting-sql-catalog-2026-10-23.json') -Encoding UTF8
