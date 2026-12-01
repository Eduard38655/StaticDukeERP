# Aggregate accounting data-quality checks only; never export customer/document rows.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data
$qualityRepo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$qualitySettings = Get-Content -LiteralPath (Join-Path $qualityRepo 'src/Presentation/Api/DukeERP.Api/appsettings.Development.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$qualityBuilder = [System.Data.SqlClient.SqlConnectionStringBuilder]::new($qualitySettings.ConnectionStrings.Duke)
$qualityBuilder['Data Source'] = '.'
$qualityBuilder['Connect Timeout'] = 15
$qualityBuilder['Application Name'] = 'DukeERP Accounting ReadOnly Quality'
$qualityEvidence = [ordered]@{ checkedUtc = [DateTime]::UtcNow.ToString('o'); source = 'L, verified against MCP; aggregate SELECT only'; databases = @() }
foreach ($qualityDatabase in @('duke','duke2')) {
    $qualityBuilder['Initial Catalog'] = $qualityDatabase
    $qualityConnection = [System.Data.SqlClient.SqlConnection]::new($qualityBuilder.ConnectionString)
    try {
        $qualityConnection.Open()
        $qualityCommand = $qualityConnection.CreateCommand()
        $qualityCommand.CommandTimeout = 30
        $qualityCommand.CommandText = @'
SELECT CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)) AS server_name, DB_NAME() AS database_name;
SELECT tipcue,natcue,grucue,nivcue,nulo,COUNT_BIG(*) AS matching_accounts
FROM dbo.condbfcatalogo GROUP BY tipcue,natcue,grucue,nivcue,nulo ORDER BY tipcue,natcue,grucue,nivcue,nulo;
SELECT nulo,estreg,COUNT_BIG(*) AS matching_entries,
       SUM(CASE WHEN fecreg<>CONVERT(date,fecreg) THEN CONVERT(bigint,1) ELSE 0 END) AS entries_with_time
FROM dbo.condbfregistros GROUP BY nulo,estreg ORDER BY nulo,estreg;
SELECT 'duplicate_account_codes' AS check_name,COUNT_BIG(*) AS affected_groups
FROM (SELECT codcue FROM dbo.condbfcatalogo GROUP BY codcue HAVING COUNT_BIG(*)>1) q
UNION ALL SELECT 'duplicate_entry_numbers',COUNT_BIG(*) FROM (SELECT numreg FROM dbo.condbfregistros GROUP BY numreg HAVING COUNT_BIG(*)>1) q
UNION ALL SELECT 'duplicate_type_codes',COUNT_BIG(*) FROM (SELECT codtip FROM dbo.condbftipos GROUP BY codtip HAVING COUNT_BIG(*)>1) q
UNION ALL SELECT 'duplicate_line_orders',COUNT_BIG(*) FROM (SELECT numreg,orden FROM dbo.condbfdetregistros GROUP BY numreg,orden HAVING COUNT_BIG(*)>1) q
UNION ALL SELECT 'orphan_line_account',COUNT_BIG(*) FROM dbo.condbfdetregistros d WHERE NOT EXISTS(SELECT 1 FROM dbo.condbfcatalogo c WHERE c.codcue=d.codcue)
UNION ALL SELECT 'orphan_line_header',COUNT_BIG(*) FROM dbo.condbfdetregistros d WHERE NOT EXISTS(SELECT 1 FROM dbo.condbfregistros r WHERE r.numreg=d.numreg)
UNION ALL SELECT 'orphan_header_type',COUNT_BIG(*) FROM dbo.condbfregistros r WHERE NOT EXISTS(SELECT 1 FROM dbo.condbftipos t WHERE t.codtip=r.codtip)
UNION ALL SELECT 'missing_account_parent',COUNT_BIG(*) FROM dbo.condbfcatalogo c WHERE NULLIF(RTRIM(c.cuecon),'') IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.condbfcatalogo p WHERE p.codcue=c.cuecon)
UNION ALL SELECT 'account_self_parent',COUNT_BIG(*) FROM dbo.condbfcatalogo c WHERE NULLIF(RTRIM(c.cuecon),'') IS NOT NULL AND c.cuecon=c.codcue
UNION ALL SELECT 'nonzero_initial_account_balances',COUNT_BIG(*) FROM dbo.condbfcatalogo WHERE debini<>0 OR creini<>0
UNION ALL SELECT 'header_amounts_differ_from_details',COUNT_BIG(*) FROM dbo.condbfregistros r OUTER APPLY (SELECT SUM(CONVERT(decimal(38,2),mondeb)) AS debit,SUM(CONVERT(decimal(38,2),moncre)) AS credit FROM dbo.condbfdetregistros d WHERE d.numreg=r.numreg) t WHERE r.totdeb<>COALESCE(t.debit,0) OR r.totcre<>COALESCE(t.credit,0)
UNION ALL SELECT 'unbalanced_header',COUNT_BIG(*) FROM dbo.condbfregistros WHERE totdeb<>totcre
UNION ALL SELECT 'negative_detail_amounts',COUNT_BIG(*) FROM dbo.condbfdetregistros WHERE mondeb<0 OR moncre<0;
SELECT numper,Ordper,RTRIM(desper) AS description,fecini,fecfin,estper
FROM dbo.condbfperiodos ORDER BY numper,Ordper;
SELECT COUNT_BIG(*) AS overlapping_period_pairs FROM dbo.condbfperiodos a JOIN dbo.condbfperiodos b
 ON (a.numper<b.numper OR (a.numper=b.numper AND a.Ordper<b.Ordper))
 AND a.fecini<=b.fecfin AND b.fecini<=a.fecfin;
SELECT numero,sucursal,moneda,COUNT_BIG(*) AS matching_configuration_rows
FROM dbo.invdbfcuentas GROUP BY numero,sucursal,moneda ORDER BY numero,sucursal,moneda;
SELECT tipo,imprimir,COUNT_BIG(*) AS matching_state_definition_rows FROM dbo.condbfdetestados GROUP BY tipo,imprimir;
'@
        $qualityReader=$qualityCommand.ExecuteReader()
        $qualityEntry=[ordered]@{database=$qualityDatabase}
        foreach($qualitySection in @('identity','accountShapes','entryStates','anomalies','periods','overlappingPeriods','accountConfiguration','financialStateShapes')) {
            $qualityRows=@()
            while($qualityReader.Read()) {
                $qualityRow=[ordered]@{}
                for($qualityIndex=0;$qualityIndex -lt $qualityReader.FieldCount;$qualityIndex++) {
                    $qualityCell=$qualityReader.GetValue($qualityIndex)
                    $qualityRow[$qualityReader.GetName($qualityIndex)]=if($qualityCell -is [DBNull]){$null}else{$qualityCell}
                }
                $qualityRows+=[pscustomobject]$qualityRow
            }
            $qualityEntry[$qualitySection]=$qualityRows
            $null=$qualityReader.NextResult()
        }
        $qualityReader.Close()
        if($qualityEntry.identity[0].server_name -ne 'L' -or $qualityEntry.identity[0].database_name -ne $qualityDatabase){throw 'Unexpected database identity.'}
        $qualityEvidence.databases+=[pscustomobject]$qualityEntry
        [pscustomobject]@{Database=$qualityDatabase;Anomalies=$qualityEntry.anomalies;Periods=$qualityEntry.periods.Count} | ConvertTo-Json -Depth 5
    } finally {$qualityConnection.Dispose()}
}
$qualityEvidence | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'evidence/accounting-data-quality-2026-10-23.json') -Encoding UTF8
