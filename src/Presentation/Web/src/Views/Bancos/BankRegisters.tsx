import { Access } from "@/modules/security/PermissionAccess";
import { useEffect, useMemo, useRef, useState } from "react";
import {
  pdf,
  Document as PdfDocument,
  Page as PdfPage,
  Text as PdfText,
  View as PdfView,
  StyleSheet,
} from "@react-pdf/renderer";
import { FiDownload, FiEdit2, FiPlus, FiXCircle } from "react-icons/fi";
import { type BankAccount, type BankRegister } from "@/api/Banks";
import { CancelarDialog } from "@/modules/cxpBancos/components/Comunes";
import { MovimientoBancarioDialog } from "@/modules/cxpBancos/components/BancosProcesos";
import { cancelarMovimientoBancario } from "@/modules/cxpBancos/cxpBancosApi";
import { useBankTreasuryStore } from "@/store/useBankTreasuryStore";
import { ResponsiveTable } from "@/components/ui/ResponsiveTable";
import { ErrorNotice, ListSkeleton } from "@/components/ui/StatusViews";

const money = new Intl.NumberFormat("es-DO", {
  style: "currency",
  currency: "DOP",
});
const date = new Intl.DateTimeFormat("es-DO");
const styles = StyleSheet.create({
  page: { padding: 28, fontSize: 9 },
  title: { fontSize: 16, marginBottom: 8 },
  row: {
    flexDirection: "row",
    borderBottom: "1px solid #ddd",
    paddingVertical: 4,
  },
  date: { width: "18%" },
  description: { width: "28%" },
  amount: { width: "27%", textAlign: "right" },
});

function MovementPdf({
  account,
  bank,
  items,
}: {
  account: BankAccount;
  bank: string;
  items: BankRegister[];
}) {
  const debit = items.reduce((sum, item) => sum + item.totdeb, 0);
  const credit = items.reduce((sum, item) => sum + item.totcre, 0);
  return (
    <PdfDocument>
      <PdfPage size="A4" style={styles.page}>
        <PdfText style={styles.title}>Movimientos bancarios</PdfText>
        <PdfText>Banco: {bank || "No disponible"}</PdfText>
        <PdfText>
          Cuenta: {account.numcue.trim()} · {account.descue.trim()}
        </PdfText>
        <PdfText>
          Periodo:{" "}
          {items.length
            ? `${date.format(items[0].fecreg)} a ${date.format(items[items.length - 1].fecreg)}`
            : "Sin movimientos"}
        </PdfText>
        <PdfView style={{ marginTop: 16 }}>
          <PdfView style={styles.row}>
            <PdfText style={styles.date}>Fecha</PdfText>
            <PdfText style={styles.description}>Descripción</PdfText>
            <PdfText style={styles.amount}>Débito</PdfText>
            <PdfText style={styles.amount}>Crédito</PdfText>
          </PdfView>
          {items.map((item) => (
            <PdfView key={item.numreg} style={styles.row}>
              <PdfText style={styles.date}>{date.format(item.fecreg)}</PdfText>
              <PdfText style={styles.description}>{item.desreg}</PdfText>
              <PdfText style={styles.amount}>
                {money.format(item.totdeb)}
              </PdfText>
              <PdfText style={styles.amount}>
                {money.format(item.totcre)}
              </PdfText>
            </PdfView>
          ))}
        </PdfView>
        <PdfText style={{ marginTop: 14 }}>
          TotDeb: {money.format(debit)} · TotCre: {money.format(credit)} ·
          Transacciones: {items.length} · Balance:{" "}
          {money.format(account.balini + debit - credit)}
        </PdfText>
      </PdfPage>
    </PdfDocument>
  );
}

export default function BankRegisters() {
  const {
    registers,
    accounts,
    bankNames,
    loading,
    error,
    loadRegisters,
  } = useBankTreasuryStore();
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [search, setSearch] = useState("");
  const [item, setItem] = useState<BankRegister | null>(null);
  const [formOpen, setFormOpen] = useState(false);
  const [cancelTarget, setCancelTarget] = useState<number | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const detailRef = useRef<HTMLDivElement>(null);
  // En móvil y tablet el detalle queda debajo de la lista de cuentas: al elegir una, se lleva a la vista.
  const selectAccount = (id: number) => {
    setSelectedId(id);
    if (typeof window.matchMedia === "function" && window.matchMedia("(max-width: 63.99rem)").matches) {
      window.requestAnimationFrame(() => detailRef.current?.scrollIntoView({ block: "start", behavior: "smooth" }));
    }
  };
  useEffect(() => {
    void loadRegisters();
  }, [loadRegisters]);
  const accountMap = useMemo(
    () => new Map(accounts.map((account) => [account.codcue, account])),
    [accounts],
  );
  const groups = useMemo(() => {
    const map = new Map<string, [number, BankRegister[]]>();
    registers
      .filter(
        (row) =>
          !search ||
          `${row.numreg} ${row.desreg} ${row.codtra} ${row.ncfreg}`
            .toLowerCase()
            .includes(search.toLowerCase()),
      )
      .forEach((row) => {
        const key =
          row.numcue?.trim() ||
          accountMap.get(row.codcue)?.numcue.trim() ||
          String(row.codcue);
        const current = map.get(key);
        map.set(key, [row.codcue, [...(current?.[1] ?? []), row]]);
      });
    return [...map.values()];
  }, [accountMap, registers, search]);
  const items =
    selectedId === null
      ? []
      : (groups.find(([id]) => id === selectedId)?.[1] ?? []);
  const account =
    selectedId === null
      ? null
      : (accountMap.get(selectedId) ??
        (items[0]
          ? ({
              codcue: items[0].codcue,
              numcue: items[0].numcue ?? String(items[0].codcue),
              descue: items[0].descue ?? "",
              codban: 0,
              balini: 0,
            } as BankAccount)
          : null));
  const debit = items.reduce((sum, row) => sum + row.totdeb, 0);
  const credit = items.reduce((sum, row) => sum + row.totcre, 0);
  const refresh = async () => {
    await loadRegisters();
  };
  const download = async () => {
    if (!account) return;
    const blob = await pdf(
      <MovementPdf
        account={account}
        bank={bankNames.get(account.codban) ?? ""}
        items={items}
      />,
    ).toBlob();
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = `movimientos-${account.numcue.trim()}.pdf`;
    link.click();
    URL.revokeObjectURL(url);
  };
  return (
    <section className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="text-sm text-muted-foreground">Tesorería</p>
          <h1 className="text-2xl font-semibold">Registros bancarios</h1>
          <p className="text-sm text-muted-foreground">
            Movimientos agrupados por número de cuenta.
          </p>
        </div>
        <Access code={425} capability="create"><button
          type="button"
          onClick={() => {
            setItem(null);
            setFormOpen(true);
          }}
          className="inline-flex items-center gap-2 rounded-md bg-primary px-4 py-2 text-white pointer-coarse:min-h-11 active:opacity-80"
        >
          <FiPlus /> Nuevo registro
        </button></Access>
      </div>
      <input
        value={search}
        onChange={(event) => setSearch(event.target.value)}
        placeholder="Buscar por descripción, referencia o NCF"
        className="h-10 w-full rounded-md border bg-background px-3 text-sm"
      />
      {notice && (
        <p role="status" className="rounded-xl border border-emerald-300 bg-emerald-50 px-3 py-2 text-sm text-emerald-800">
          {notice}
        </p>
      )}
      {error && <ErrorNotice error={error} onRetry={() => void loadRegisters()} retrying={loading} />}
      {loading ? (
        <div className="rounded-lg border bg-card">
          <ListSkeleton rows={5} label="Cargando movimientos..." />
        </div>
      ) : (
        <div className="grid gap-4 lg:grid-cols-[280px_1fr]">
          <div className="space-y-2">
            {groups.map(([id, rows]) => {
              const rowAccount = accountMap.get(id);
              const firstRow = rows[0];
              return (
                <button
                  type="button"
                  key={id}
                  onClick={() => selectAccount(id)}
                  aria-pressed={selectedId === id}
                  className={`w-full rounded-lg border p-4 text-left ${selectedId === id ? "border-primary bg-primary/5" : "bg-card"}`}
                >
                  <span className="font-mono text-sm">
                    {firstRow?.numcue?.trim() ||
                      rowAccount?.numcue?.trim() ||
                      `Cuenta ${id}`}
                  </span>
                  <span className="mt-1 block text-sm text-muted-foreground">
                    {firstRow?.descue?.trim() ||
                      rowAccount?.descue?.trim() ||
                      "Sin descripción"}
                  </span>
                  <span className="mt-2 block text-xs text-muted-foreground">
                    {rows.length} movimientos
                  </span>
                </button>
              );
            })}
          </div>
          <div ref={detailRef} className="scroll-mt-4 rounded-lg border bg-card p-4">
            {!account ? (
              <p className="py-12 text-center text-sm text-muted-foreground">
                Seleccione un grupo de cuenta.
              </p>
            ) : (
              <>
                <div className="flex flex-wrap justify-between gap-3">
                  <div>
                    <p className="text-sm text-muted-foreground">
                      {bankNames.get(account.codban) ||
                        items[0]?.banco?.trim() ||
                        "Banco"}
                    </p>
                    <h3 className="text-xl font-semibold">
                      Cuenta {account.numcue.trim()}
                    </h3>
                    <p className="text-sm text-muted-foreground">
                      {account.descue.trim()}
                    </p>
                  </div>
                  <button
                    type="button"
                    onClick={() => void download()}
                    className="inline-flex items-center gap-2 rounded-md border px-3 py-2 text-sm"
                  >
                    <FiDownload /> PDF
                  </button>
                </div>
                <div className="my-4 grid grid-cols-2 gap-3 sm:grid-cols-4">
                  <div>
                    <span className="text-xs text-muted-foreground">
                      Total débito
                    </span>
                    <strong className="block text-red-700">
                      {money.format(debit)}
                    </strong>
                  </div>
                  <div>
                    <span className="text-xs text-muted-foreground">
                      Total crédito
                    </span>
                    <strong className="block text-emerald-700">
                      {money.format(credit)}
                    </strong>
                  </div>
                  <div>
                    <span className="text-xs text-muted-foreground">
                      Transacciones
                    </span>
                    <strong className="block">{items.length}</strong>
                  </div>
                  <div>
                    <span className="text-xs text-muted-foreground">Saldo</span>
                    <strong className="block">
                      {money.format(account.balini + debit - credit)}
                    </strong>
                  </div>
                </div>
                <ResponsiveTable wrapperClassName="overflow-x-auto" className="w-full text-sm">
                    <thead>
                      <tr className="border-b text-left">
                        <th className="p-2">Fecha</th>
                        <th className="p-2">Descripción</th>
                        <th className="p-2 text-right">Débito</th>
                        <th className="p-2 text-right">Crédito</th>
                        <th className="p-2">Acciones</th>
                      </tr>
                    </thead>
                    <tbody>
                      {items.map((row) => (
                        <tr key={row.numreg} className="border-b">
                          <td className="p-2">{date.format(row.fecreg)}</td>
                          <td className="p-2">
                            {row.desreg || row.notre1 || "Sin descripción"}
                          </td>
                          <td className="p-2 text-right">
                            {money.format(row.totdeb)}
                          </td>
                          <td className="p-2 text-right">
                            {money.format(row.totcre)}
                          </td>
                          <td className="p-2">
                            <div className="flex gap-2">
                              <Access code={425} capability="modify"><button
                                type="button"
                                className="btn-icon"
                                title="Editar"
                                aria-label={`Editar movimiento ${row.numreg}`}
                                disabled={row.nulo !== 0}
                                onClick={() => {
                                  setItem(row);
                                  setFormOpen(true);
                                }}
                              >
                                <FiEdit2 />
                              </button></Access>
                              <Access code={425} capability="cancel"><button
                                type="button"
                                className="btn-icon is-danger"
                                title="Cancelar"
                                aria-label={`Cancelar movimiento ${row.numreg}`}
                                disabled={row.nulo !== 0}
                                onClick={() => setCancelTarget(row.numreg)}
                              >
                                <FiXCircle />
                              </button></Access>
                            </div>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                </ResponsiveTable>
              </>
            )}
          </div>
        </div>
      )}
      {formOpen && (
        <MovimientoBancarioDialog
          movimiento={item}
          onClose={() => setFormOpen(false)}
          onSaved={(documento) => {
            setNotice(`Movimiento ${documento.numero} guardado. ${documento.advertencia ?? ""}`.trim());
            void refresh();
          }}
        />
      )}
      {cancelTarget !== null && (
        <CancelarDialog
          titulo="Cancelar movimiento bancario"
          documento={String(cancelTarget)}
          advertencia="No se cancelan movimientos conciliados. También se anula su entrada contable."
          onClose={() => setCancelTarget(null)}
          onConfirm={async (motivo) => {
            await cancelarMovimientoBancario(cancelTarget, { motivo });
            setNotice(`Movimiento ${cancelTarget} cancelado.`);
            await refresh();
          }}
        />
      )}
    </section>
  );
}
