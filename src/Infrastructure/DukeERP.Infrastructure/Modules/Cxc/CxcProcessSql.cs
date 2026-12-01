using DukeERP.Application.Modules.Cxc;

namespace DukeERP.Infrastructure.Modules.Cxc;

/// <summary>Consultas de detalle por tipo de documento (consultas 59–63, 109 y 110 y sus impresiones).</summary>
internal static class CxcProcessSql
{
    /// <summary>Los cobros por adelantado comparten <c>cxcdbfingresos</c> con otros ingresos; se distinguen por la letra de la secuencia 37.</summary>
    public const string AdvancePredicate =
        "EXISTS (SELECT 1 FROM dbo.Invdbfsecuencias s WHERE s.numero = 37 AND i.numreg LIKE RTRIM(s.Letra) + '%')";

    private const string Customer = """
        RTRIM(ISNULL(c.nomcli, '')) AS CustomerName, RTRIM(ISNULL(c.rnccli, '')) AS CustomerRnc,
        RTRIM(ISNULL(c.dircli, '')) AS CustomerAddress, RTRIM(ISNULL(c.telcli, '')) AS CustomerPhone
        """;

    public static string Header(string kind) => kind switch
    {
        CxcDocumentKinds.InvoiceRecords or CxcDocumentKinds.ReturnedChecks => $"""
            SELECT RTRIM(r.numreg) AS Number, r.fecreg AS Date, r.fecven AS DueDate, NULL AS DepositDate, RTRIM(ISNULL(r.horreg, '')) AS Time,
                   ISNULL(r.codcli, 0) AS CustomerId, {Customer}, RTRIM(ISNULL(v.nomemp, '')) AS SellerName, RTRIM(ISNULL(u.nomemp, '')) AS UserName,
                   RTRIM(ISNULL(r.refreg, '')) AS Reference, RTRIM(ISNULL(r.ncfreg, '')) AS Ncf, '' AS ModifiedNcf,
                   RTRIM(ISNULL(r.notre1, '')) AS Concept, RTRIM(ISNULL(r.notre2, '')) AS Note, ISNULL(r.tipreg, 0) AS Type,
                   RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation, RTRIM(ISNULL(m.desmon, '')) AS CurrencyName, ISNULL(r.tasa, 1) AS Rate,
                   ISNULL(r.totreg, 0) - ISNULL(r.totitb, 0) AS Subtotal, ISNULL(r.totdes, 0) AS Discount, ISNULL(r.totcar, 0) AS Charge,
                   ISNULL(r.totreg, 0) - ISNULL(r.totitb, 0) - ISNULL(r.monexc, 0) AS Taxed, ISNULL(r.monexc, 0) AS Exempt, ISNULL(r.totitb, 0) AS Itbis,
                   0 AS IsrRetention, 0 AS ItbisRetention, ISNULL(r.totreg, 0) AS Total, ISNULL(r.balreg, 0) AS Balance,
                   0 AS Cash, ISNULL(r.totche, 0) AS [Check], 0 AS Card, 0 AS Transfer, RTRIM(ISNULL(r.refreg, '')) AS CheckNumber,
                   RTRIM(ISNULL(b.desban, '')) AS BankName, RTRIM(ISNULL(k.numcue, '')) + CASE WHEN kb.desban IS NULL THEN '' ELSE ' · ' + RTRIM(kb.desban) END AS AccountName,
                   r.balcli AS CustomerBalanceAfter, NULL AS CustomerBalanceBefore, RTRIM(ISNULL(r.codtra, '')) AS AccountingEntry,
                   ISNULL(r.nulo, 0) AS Nulo, r.feccan AS CancelDate, RTRIM(ISNULL(r.notcan, '')) AS CancelReason, '' AS Applied
            FROM dbo.cxcdbfregistros r
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = r.codcli
            LEFT JOIN dbo.nomdbfempleados v ON v.CodEmp = r.codven
            LEFT JOIN dbo.nomdbfempleados u ON u.CodEmp = r.codusu
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = r.moneda
            LEFT JOIN dbo.bandbfbancos b ON b.codban = r.codban
            LEFT JOIN dbo.bandbfcuentas k ON k.codcue = r.codcue
            LEFT JOIN dbo.bandbfbancos kb ON kb.codban = k.codban
            WHERE r.numreg = @Number AND r.tipreg = {(kind == CxcDocumentKinds.InvoiceRecords ? 1 : 5)};
            """,
        CxcDocumentKinds.Collections => $"""
            SELECT RTRIM(o.numcob) AS Number, o.feccob AS Date, NULL AS DueDate, NULL AS DepositDate, RTRIM(ISNULL(o.horcob, '')) AS Time,
                   ISNULL(o.codcli, 0) AS CustomerId, {Customer}, RTRIM(ISNULL(v.nomemp, '')) AS SellerName, RTRIM(ISNULL(u.nomemp, '')) AS UserName,
                   RTRIM(ISNULL(o.refcob, '')) AS Reference, '' AS Ncf, '' AS ModifiedNcf, RTRIM(ISNULL(o.notpag, '')) AS Concept,
                   RTRIM(ISNULL(o.comcob, '')) AS Note, 0 AS Type,
                   RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation, RTRIM(ISNULL(m.desmon, '')) AS CurrencyName, ISNULL(o.tasa, 1) AS Rate,
                   ISNULL(o.totcob, 0) + ISNULL(o.totdes, 0) AS Subtotal, ISNULL(o.totdes, 0) AS Discount, ISNULL(o.totcar, 0) AS Charge,
                   0 AS Taxed, 0 AS Exempt, 0 AS Itbis, ISNULL(o.totretisr, 0) AS IsrRetention, ISNULL(o.totretitb, 0) AS ItbisRetention,
                   ISNULL(o.totcob, 0) AS Total, 0 AS Balance, ISNULL(o.totefe, 0) AS Cash, ISNULL(o.totche, 0) AS [Check],
                   ISNULL(o.tottar, 0) AS Card, ISNULL(o.tottra, 0) + ISNULL(o.totdep, 0) AS Transfer,
                   CASE WHEN ISNULL(o.numche, 0) = 0 THEN '' ELSE CONVERT(varchar(20), o.numche) END AS CheckNumber,
                   RTRIM(ISNULL(o.desban, '')) AS BankName, '' AS AccountName, o.balcli AS CustomerBalanceAfter,
                   -- Balance anterior de CXCREPCOBROS01: BalCli + totcob + totdes − totcar + retenciones.
                   o.balcli + o.totcob + o.totdes - o.totcar + ISNULL(o.totretisr, 0) + ISNULL(o.totretitb, 0) AS CustomerBalanceBefore,
                   RTRIM(ISNULL(o.codtra, '')) AS AccountingEntry, ISNULL(o.nulo, 0) AS Nulo, o.feccan AS CancelDate,
                   RTRIM(ISNULL(o.notcan, '')) AS CancelReason, '' AS Applied
            FROM dbo.cxcdbfcobros o
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = o.codcli
            LEFT JOIN dbo.nomdbfempleados v ON v.CodEmp = o.codven
            LEFT JOIN dbo.nomdbfempleados u ON u.CodEmp = o.codusu
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = o.moneda
            WHERE o.numcob = @Number;
            """,
        CxcDocumentKinds.Notes => $"""
            SELECT RTRIM(n.numreg) AS Number, n.fecreg AS Date, NULL AS DueDate, NULL AS DepositDate, RTRIM(ISNULL(n.horreg, '')) AS Time,
                   ISNULL(n.codcli, 0) AS CustomerId, {Customer}, RTRIM(ISNULL(v.nomemp, '')) AS SellerName, RTRIM(ISNULL(u.nomemp, '')) AS UserName,
                   RTRIM(ISNULL(n.refreg, '')) AS Reference, RTRIM(ISNULL(n.ncfreg, '')) AS Ncf, RTRIM(ISNULL(n.ncffac, '')) AS ModifiedNcf,
                   RTRIM(ISNULL(n.conreg, '')) AS Concept, RTRIM(ISNULL(n.numfac, '')) AS Note, ISNULL(n.TipReg, 0) AS Type,
                   RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation, RTRIM(ISNULL(m.desmon, '')) AS CurrencyName, ISNULL(n.Tasa, 1) AS Rate,
                   ISNULL(n.totgra, 0) + ISNULL(n.totexe, 0) AS Subtotal, 0 AS Discount, 0 AS Charge, ISNULL(n.totgra, 0) AS Taxed,
                   ISNULL(n.totexe, 0) AS Exempt, ISNULL(n.totitb, 0) AS Itbis, 0 AS IsrRetention, 0 AS ItbisRetention,
                   ISNULL(n.totreg, 0) AS Total, 0 AS Balance, 0 AS Cash, 0 AS [Check], 0 AS Card, 0 AS Transfer, '' AS CheckNumber,
                   '' AS BankName, '' AS AccountName, n.balcli AS CustomerBalanceAfter, NULL AS CustomerBalanceBefore,
                   RTRIM(ISNULL(n.codtra, '')) AS AccountingEntry, ISNULL(n.nulo, 0) AS Nulo, n.feccan AS CancelDate,
                   RTRIM(ISNULL(n.notcan, '')) AS CancelReason, '' AS Applied
            FROM dbo.cxcdbfdebcre n
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = n.codcli
            LEFT JOIN dbo.nomdbfempleados v ON v.CodEmp = n.codven
            LEFT JOIN dbo.nomdbfempleados u ON u.CodEmp = n.codusu
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = n.moneda
            WHERE n.numreg = @Number;
            """,
        CxcDocumentKinds.OtherIncome or CxcDocumentKinds.Advances => $"""
            SELECT RTRIM(i.numreg) AS Number, i.fecreg AS Date, NULL AS DueDate, NULL AS DepositDate, RTRIM(ISNULL(i.horreg, '')) AS Time,
                   ISNULL(i.codcli, 0) AS CustomerId, COALESCE(NULLIF(RTRIM(c.nomcli), ''), RTRIM(ISNULL(i.nomcli, ''))) AS CustomerName,
                   RTRIM(ISNULL(c.rnccli, '')) AS CustomerRnc, RTRIM(ISNULL(c.dircli, '')) AS CustomerAddress, RTRIM(ISNULL(c.telcli, '')) AS CustomerPhone,
                   '' AS SellerName, RTRIM(ISNULL(u.nomemp, '')) AS UserName, RTRIM(ISNULL(i.refreg, '')) AS Reference, '' AS Ncf, '' AS ModifiedNcf,
                   RTRIM(ISNULL(i.conreg, '')) AS Concept, RTRIM(ISNULL(i.notpag, '')) AS Note, ISNULL(i.idtipo, 0) AS Type,
                   RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation, RTRIM(ISNULL(m.desmon, '')) AS CurrencyName, ISNULL(i.Tasa, 1) AS Rate,
                   ISNULL(i.totreg, 0) AS Subtotal, 0 AS Discount, 0 AS Charge, 0 AS Taxed, 0 AS Exempt, 0 AS Itbis, 0 AS IsrRetention,
                   0 AS ItbisRetention, ISNULL(i.totreg, 0) AS Total, ISNULL(i.balreg, 0) AS Balance, ISNULL(i.totefe, 0) AS Cash,
                   ISNULL(i.totche, 0) AS [Check], ISNULL(i.tottar, 0) AS Card, ISNULL(i.tottra, 0) AS Transfer, '' AS CheckNumber,
                   RTRIM(ISNULL(t.Descripcion, '')) AS BankName, '' AS AccountName, NULL AS CustomerBalanceAfter, NULL AS CustomerBalanceBefore,
                   RTRIM(ISNULL(i.codtra, '')) AS AccountingEntry, ISNULL(i.nulo, 0) AS Nulo, i.feccan AS CancelDate,
                   RTRIM(ISNULL(i.notcan, '')) AS CancelReason, '' AS Applied
            FROM dbo.cxcdbfingresos i
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = i.codcli AND i.codcli > 0
            LEFT JOIN dbo.nomdbfempleados u ON u.CodEmp = i.codusu
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = i.moneda
            LEFT JOIN dbo.cxcdbfingresos_tipos t ON t.idtipo = i.idtipo
            WHERE i.numreg = @Number AND {(kind == CxcDocumentKinds.Advances ? string.Empty : "NOT ")}{AdvancePredicate};
            """,
        _ => $"""
            SELECT RTRIM(f.numcob) AS Number, f.feccob AS Date, NULL AS DueDate, f.fecDep AS DepositDate, RTRIM(ISNULL(f.horcob, '')) AS Time,
                   ISNULL(f.codcli, 0) AS CustomerId, {Customer}, RTRIM(ISNULL(v.nomemp, '')) AS SellerName, RTRIM(ISNULL(u.nomemp, '')) AS UserName,
                   RTRIM(ISNULL(f.refcob, '')) AS Reference, '' AS Ncf, '' AS ModifiedNcf, '' AS Concept, RTRIM(ISNULL(f.estcob, '')) AS Note,
                   0 AS Type, RTRIM(ISNULL(m.abrmon, '')) AS CurrencyAbbreviation, RTRIM(ISNULL(m.desmon, '')) AS CurrencyName,
                   ISNULL(f.Tasa, 1) AS Rate, ISNULL(f.totcob, 0) AS Subtotal, 0 AS Discount, 0 AS Charge, 0 AS Taxed, 0 AS Exempt, 0 AS Itbis,
                   0 AS IsrRetention, 0 AS ItbisRetention, ISNULL(f.totcob, 0) AS Total, 0 AS Balance, 0 AS Cash, ISNULL(f.totcob, 0) AS [Check],
                   0 AS Card, 0 AS Transfer, CONVERT(varchar(20), f.NumChe) AS CheckNumber, RTRIM(ISNULL(b.desban, '')) AS BankName,
                   '' AS AccountName, NULL AS CustomerBalanceAfter, NULL AS CustomerBalanceBefore, '' AS AccountingEntry,
                   ISNULL(f.nulo, 0) AS Nulo, f.feccan AS CancelDate, RTRIM(ISNULL(f.notcan, '')) AS CancelReason,
                   RTRIM(ISNULL(f.estcob, '')) AS Applied
            FROM dbo.cxcdbfchequesfuturos f
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes c ON c.codcli = f.codcli
            LEFT JOIN dbo.nomdbfempleados v ON v.CodEmp = f.codven
            LEFT JOIN dbo.nomdbfempleados u ON u.CodEmp = f.codusu
            LEFT JOIN dbo.invdbfmonedas m ON m.codmon = f.Moneda
            LEFT JOIN dbo.bandbfbancos b ON b.codban = f.codBan
            WHERE f.numcob = @Number;
            """
    };

    public static string Lines(string kind) => kind switch
    {
        CxcDocumentKinds.InvoiceRecords => """
            SELECT CONVERT(varchar(10), d.orden) AS Document, CAST(NULL AS datetime) AS Date, RTRIM(ISNULL(d.Desconc, '')) AS Description,
                   ISNULL(d.Canven, 0) AS Quantity, ISNULL(d.Preven, 0) AS Price, ISNULL(d.monimp, 0) AS Amount, ISNULL(d.mondes, 0) AS Discount,
                   CAST(0 AS decimal(18,2)) AS Charge, CAST(0 AS decimal(18,2)) AS IsrRetention, CAST(0 AS decimal(18,2)) AS ItbisRetention, ISNULL(d.monitb, 0) AS Itbis,
                   ISNULL(d.monimp, 0) + ISNULL(d.monitb, 0) AS Net, CAST(0 AS decimal(18,2)) AS Balance
            FROM dbo.cxcdbfdetregistrosfacturas d WHERE d.Numreg = @Number ORDER BY d.orden;
            """,
        CxcDocumentKinds.Collections => """
            SELECT RTRIM(d.numreg) AS Document, d.fecreg AS Date, RTRIM(ISNULL(r.refreg, '')) AS Description, CAST(0 AS decimal(18,2)) AS Quantity, CAST(0 AS decimal(18,2)) AS Price,
                   d.moncob AS Amount, ISNULL(d.mondes, 0) AS Discount, ISNULL(d.moncar, 0) AS Charge, ISNULL(d.monretisr, 0) AS IsrRetention,
                   ISNULL(d.monretitb, 0) AS ItbisRetention, CAST(0 AS decimal(18,2)) AS Itbis, ISNULL(d.monnet, 0) AS Net, ISNULL(d.balreg, 0) AS Balance
            FROM dbo.cxcdbfdetcobros d LEFT JOIN dbo.cxcdbfregistros r ON r.numreg = d.numreg
            WHERE d.numcob = @Number ORDER BY d.fecreg, d.numreg;
            """,
        CxcDocumentKinds.Notes => """
            SELECT RTRIM(d.numfac) AS Document, r.fecreg AS Date, RTRIM(ISNULL(r.ncfreg, '')) AS Description, CAST(0 AS decimal(18,2)) AS Quantity, CAST(0 AS decimal(18,2)) AS Price,
                   d.monreg AS Amount, CAST(0 AS decimal(18,2)) AS Discount, CAST(0 AS decimal(18,2)) AS Charge, CAST(0 AS decimal(18,2)) AS IsrRetention, CAST(0 AS decimal(18,2)) AS ItbisRetention, ISNULL(d.monitb, 0) AS Itbis,
                   ISNULL(d.mongra, 0) + ISNULL(d.monexe, 0) AS Net, ISNULL(r.balreg, 0) AS Balance
            FROM dbo.cxcdbfdetdebcre d LEFT JOIN dbo.cxcdbfregistros r ON r.numreg = d.numfac
            WHERE d.numreg = @Number ORDER BY d.numfac;
            """,
        CxcDocumentKinds.FutureChecks => """
            SELECT RTRIM(d.numreg) AS Document, d.fecreg AS Date, '' AS Description, CAST(0 AS decimal(18,2)) AS Quantity, CAST(0 AS decimal(18,2)) AS Price, d.moncob AS Amount,
                   CAST(0 AS decimal(18,2)) AS Discount, CAST(0 AS decimal(18,2)) AS Charge, CAST(0 AS decimal(18,2)) AS IsrRetention, CAST(0 AS decimal(18,2)) AS ItbisRetention, CAST(0 AS decimal(18,2)) AS Itbis, ISNULL(d.monnet, 0) AS Net,
                   ISNULL(d.balreg, 0) AS Balance
            FROM dbo.cxcdbfdetchequesfuturos d WHERE d.numcob = @Number ORDER BY d.fecreg, d.numreg;
            """,
        CxcDocumentKinds.Advances => """
            SELECT RTRIM(a.numfac) AS Document, d.feccob AS Date, RTRIM(a.numcob) AS Description, CAST(0 AS decimal(18,2)) AS Quantity, CAST(0 AS decimal(18,2)) AS Price, a.monto AS Amount,
                   CAST(0 AS decimal(18,2)) AS Discount, CAST(0 AS decimal(18,2)) AS Charge, CAST(0 AS decimal(18,2)) AS IsrRetention, CAST(0 AS decimal(18,2)) AS ItbisRetention, CAST(0 AS decimal(18,2)) AS Itbis, a.monto AS Net, CAST(0 AS decimal(18,2)) AS Balance
            FROM dbo.cxcdbfcobrosadelantos a LEFT JOIN dbo.cxcdbfcobros_depositos d ON d.numcob = a.numcob
            WHERE a.refcob = @Number AND ISNULL(a.nulo, 0) = 0 AND ISNULL(d.nulo, 0) = 0 ORDER BY d.feccob, a.numcob;
            """,
        _ => "SELECT TOP (0) '' AS Document, CAST(NULL AS datetime) AS Date, '' AS Description, CAST(0 AS decimal(18,2)) AS Quantity, CAST(0 AS decimal(18,2)) AS Price, CAST(0 AS decimal(18,2)) AS Amount, CAST(0 AS decimal(18,2)) AS Discount, CAST(0 AS decimal(18,2)) AS Charge, CAST(0 AS decimal(18,2)) AS IsrRetention, CAST(0 AS decimal(18,2)) AS ItbisRetention, CAST(0 AS decimal(18,2)) AS Itbis, CAST(0 AS decimal(18,2)) AS Net, CAST(0 AS decimal(18,2)) AS Balance;"
    };
}

internal sealed record DetailRow
{
    public string Number { get; init; } = string.Empty;
    public DateTime Date { get; init; }
    public DateTime? DueDate { get; init; }
    public DateTime? DepositDate { get; init; }
    public string Time { get; init; } = string.Empty;
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string CustomerRnc { get; init; } = string.Empty;
    public string CustomerAddress { get; init; } = string.Empty;
    public string CustomerPhone { get; init; } = string.Empty;
    public string SellerName { get; init; } = string.Empty;
    public string UserName { get; init; } = string.Empty;
    public string Reference { get; init; } = string.Empty;
    public string Ncf { get; init; } = string.Empty;
    public string ModifiedNcf { get; init; } = string.Empty;
    public string Concept { get; init; } = string.Empty;
    public string Note { get; init; } = string.Empty;
    public int Type { get; init; }
    public string CurrencyAbbreviation { get; init; } = string.Empty;
    public string CurrencyName { get; init; } = string.Empty;
    public decimal Rate { get; init; }
    public decimal Subtotal { get; init; }
    public decimal Discount { get; init; }
    public decimal Charge { get; init; }
    public decimal Taxed { get; init; }
    public decimal Exempt { get; init; }
    public decimal Itbis { get; init; }
    public decimal IsrRetention { get; init; }
    public decimal ItbisRetention { get; init; }
    public decimal Total { get; init; }
    public decimal Balance { get; init; }
    public decimal Cash { get; init; }
    public decimal Check { get; init; }
    public decimal Card { get; init; }
    public decimal Transfer { get; init; }
    public string CheckNumber { get; init; } = string.Empty;
    public string BankName { get; init; } = string.Empty;
    public string AccountName { get; init; } = string.Empty;
    public decimal? CustomerBalanceAfter { get; init; }
    public decimal? CustomerBalanceBefore { get; init; }
    public string AccountingEntry { get; init; } = string.Empty;
    public int Nulo { get; init; }
    public DateTime? CancelDate { get; init; }
    public string CancelReason { get; init; } = string.Empty;
    public string Applied { get; init; } = string.Empty;

    public CxcDocumentDetail ToDetail(string kind, IReadOnlyList<CxcDocumentLine> lines, IReadOnlyList<CxcAccountingLine> accounting)
    {
        var cancelled = Nulo != 0;
        var status = cancelled ? "Anulado" : kind switch
        {
            CxcDocumentKinds.FutureChecks => Applied.Length > 0 ? $"Cobrado ({Applied})" : "Pendiente",
            CxcDocumentKinds.Advances or CxcDocumentKinds.InvoiceRecords or CxcDocumentKinds.ReturnedChecks =>
                Balance == 0 ? "Saldado" : Balance == Total ? "Pendiente" : "Abonado",
            _ => "Activo"
        };
        var typeDescription = kind switch
        {
            CxcDocumentKinds.Notes => Type == 1 ? "Nota de débito" : "Nota de crédito",
            CxcDocumentKinds.InvoiceRecords => "Registro de factura",
            CxcDocumentKinds.ReturnedChecks => "Cheque devuelto",
            CxcDocumentKinds.Collections => "Recibo de ingreso",
            CxcDocumentKinds.OtherIncome => "Otro ingreso",
            CxcDocumentKinds.Advances => "Cobro por adelantado",
            _ => "Cheque futuro"
        };
        return new CxcDocumentDetail
        {
            Kind = kind, Number = Number, Date = Date, DueDate = DueDate, DepositDate = DepositDate, Time = Time,
            CustomerId = CustomerId, CustomerName = CustomerName, CustomerRnc = CustomerRnc, CustomerAddress = CustomerAddress,
            CustomerPhone = CustomerPhone, SellerName = SellerName, UserName = UserName, Reference = Reference, Ncf = Ncf,
            ModifiedNcf = ModifiedNcf, Concept = Concept, Note = Note, Type = Type, TypeDescription = typeDescription,
            CurrencyAbbreviation = CurrencyAbbreviation, CurrencyName = CurrencyName, Rate = Rate == 0 ? 1 : Rate, Subtotal = Subtotal,
            Discount = Discount, Charge = Charge, Taxed = Taxed, Exempt = Exempt, Itbis = Itbis, IsrRetention = IsrRetention,
            ItbisRetention = ItbisRetention, Total = Total, Balance = Balance, Cash = Cash, Check = Check, Card = Card, Transfer = Transfer,
            CheckNumber = CheckNumber, BankName = BankName, AccountName = AccountName, CustomerBalanceAfter = CustomerBalanceAfter,
            CustomerBalanceBefore = CustomerBalanceBefore, AccountingEntry = AccountingEntry, Status = status, Cancelled = cancelled,
            CancelDate = cancelled ? CancelDate : null, CancelReason = cancelled ? CancelReason : string.Empty, Lines = lines,
            AccountingLines = accounting
        };
    }
}
