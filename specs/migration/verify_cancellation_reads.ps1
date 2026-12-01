# Compile the cancellation SELECT shapes without returning business rows or executing commercial SPs.
. (Join-Path $PSScriptRoot 'inspect_explicit_instance.ps1') | Out-Null
$explicitBuilder['Initial Catalog']='duke'
$compileConnection=[System.Data.SqlClient.SqlConnection]::new($explicitBuilder.ConnectionString)
$compileResults=@()
try {
  $compileConnection.Open()
  $compileQueries=@{
    CashHeader=@'
SELECT TOP (0) h.numcua AS Number,h.feccua AS Date,CAST(h.Sucursal AS int) AS BranchId,
 h.nulo AS RawStatus,h.feccan AS CancellationDate,h.usucan AS CanceledBy,
 COALESCE(h.notcan,'') AS CancellationReason,
 (SELECT h.* FOR JSON PATH,INCLUDE_NULL_VALUES,WITHOUT_ARRAY_WRAPPER) AS Snapshot
FROM dbo.invdbfcuadrecaja h WHERE h.numcua=@Number;
'@
  }
  foreach($compileSource in @(
    @{Name='SalesPrimary';Table='duke.dbo.invdbfventas';Column='numfac'},
    @{Name='SalesSecondary';Table='duke2.dbo.invdbfventas';Column='numfac'},
    @{Name='IncomePrimary';Table='duke.dbo.cxcdbfingresos';Column='numreg'},
    @{Name='IncomeSecondary';Table='duke2.dbo.cxcdbfingresos';Column='numreg'})) {
    $compileQueries[$compileSource.Name] = @"
WITH identities AS (SELECT $($compileSource.Column) AS DocumentNumber,COUNT_BIG(*) AS IdentityCount
 FROM $($compileSource.Table) GROUP BY $($compileSource.Column))
SELECT TOP (0) @Source AS Source,RTRIM(CONVERT(nvarchar(30),m.$($compileSource.Column))) AS Number,
 CAST(m.sucursal AS int) AS BranchId,CAST(m.nulo AS int) AS RawStatus,i.IdentityCount
FROM $($compileSource.Table) m INNER JOIN identities i ON i.DocumentNumber=m.$($compileSource.Column)
WHERE m.faccer=@Number;
"@
    $compileQueries[$compileSource.Name+'Cleared'] = @"
SELECT TOP (0) RTRIM(CONVERT(nvarchar(30),$($compileSource.Column))) AS Number,COUNT_BIG(*) AS Matches,
 SUM(CONVERT(bigint,CASE WHEN faccer=0 AND sucursal=@BranchId THEN 1 ELSE 0 END)) AS Cleared
FROM $($compileSource.Table) WHERE $($compileSource.Column) IN (@Document) GROUP BY $($compileSource.Column);
"@
  }
  foreach($compileName in $compileQueries.Keys) {
    $compileCommand=$compileConnection.CreateCommand()
    $compileCommand.CommandTimeout=15
    $compileCommand.CommandText=$compileQueries[$compileName]
    $null=$compileCommand.Parameters.Add('@Number',[System.Data.SqlDbType]::Int)
    $compileCommand.Parameters['@Number'].Value=-2147483648
    $null=$compileCommand.Parameters.Add('@Source',[System.Data.SqlDbType]::NVarChar,100)
    $compileCommand.Parameters['@Source'].Value='Synthetic schema check'
    $null=$compileCommand.Parameters.Add('@BranchId',[System.Data.SqlDbType]::Int)
    $compileCommand.Parameters['@BranchId'].Value=-2147483648
    $null=$compileCommand.Parameters.Add('@Document',[System.Data.SqlDbType]::VarChar,10)
    $compileCommand.Parameters['@Document'].Value='QA-SCHEMA'
    $compileReader=$compileCommand.ExecuteReader()
    $compileFields=@()
    for($compileIndex=0;$compileIndex -lt $compileReader.FieldCount;$compileIndex++) {
      $compileFields+=[pscustomobject]@{name=$compileReader.GetName($compileIndex);type=$compileReader.GetFieldType($compileIndex).FullName}
    }
    if($compileReader.Read()) { throw 'A schema-only SELECT returned a row.' }
    $compileReader.Close()
    $compileResults+=[pscustomobject]@{query=$compileName;columns=$compileFields;rows=0}
    $compileCommand.Dispose()
  }
  [ordered]@{checkedUtc=[DateTime]::UtcNow.ToString('o');server='L';database='duke';scope='TOP(0) SELECT only; no business rows, locks or procedures executed';results=$compileResults} |
    ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'evidence/cancellation-select-compilation-2026-10-18.json') -Encoding UTF8
  [pscustomobject]@{CompiledQueries=$compileResults.Count;BusinessRows=0}
}
catch { throw 'Read-only cancellation SELECT compilation failed. Details suppressed to protect connection information.' }
finally {$compileConnection.Dispose()}
