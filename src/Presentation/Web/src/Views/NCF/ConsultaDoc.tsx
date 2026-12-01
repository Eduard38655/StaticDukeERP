import { useNCFStore } from "@/store/useNCFStore";
import { useState, type FormEvent } from "react";
import { FiEye, FiFileText, FiInfo, FiSearch } from "react-icons/fi";
import { NcfEmptyRow, NcfError, NcfPanel } from "./NcfPanel";
import { formatDateTime } from "./ncfFormat";

// Solo cambia el color del badge; el texto mostrado es siempre el estado recibido.
const statusBadge = (estado: string) =>
  /acept/i.test(estado)
    ? "badge-success"
    : /rechaz|error/i.test(estado)
      ? "badge-danger"
      : /proces|pendien|recib/i.test(estado)
        ? "badge-warning"
        : "badge-neutral";

function ConsultasDoc() {
  const [startDate, setStartDate] = useState("");
  const [endDate, setEndDate] = useState("");
  const [search, setSearch] = useState("");
  const [submittedSearch, setSubmittedSearch] = useState("");
  const documents = useNCFStore((state) => state.documentosElectronicos);
  const selectedDocument = useNCFStore((state) => state.documentoElectronicoSeleccionado);
  const totalDocuments = useNCFStore((state) => state.totalDocumentos);
  const loading = useNCFStore((state) => state.loadingDocumentos);
  const error = useNCFStore((state) => state.errorDocumentos);
  const detailError = useNCFStore((state) => state.errorDetalleDocumento);
  const loadDocuments = useNCFStore((state) => state.CargarDocumentosElectronicos);
  const loadDocument = useNCFStore((state) => state.ConsultarDocumentoElectronico);
  const invalidRange = Boolean(startDate && endDate && startDate > endDate);

  const submit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (invalidRange) {
      return;
    }
    setSubmittedSearch(search.trim());
    void loadDocuments({
      startDate: startDate || undefined,
      endDate: endDate || undefined,
      search: search.trim() || undefined,
      page: 1,
      pageSize: 25,
    });
  };

  return (
    <div className="space-y-4">
      <NcfPanel
        id="ncf-documents-title"
        title="Consulta de documentos e-CF"
        description="Busca el estado registrado por NCF, documento o Track ID."
        icon={FiFileText}
        busy={loading}
        toolbar={
          <form className="flex flex-wrap items-end gap-3" onSubmit={submit} role="search">
            <label className="field w-40">
              <span className="field-label">Fecha inicial</span>
              <input
                type="date"
                value={startDate}
                max={endDate || undefined}
                onChange={(event) => setStartDate(event.target.value)}
              />
            </label>
            <label className="field w-40">
              <span className="field-label">Hasta</span>
              <input
                type="date"
                value={endDate}
                min={startDate || undefined}
                onChange={(event) => setEndDate(event.target.value)}
              />
            </label>
            <label className="field w-56">
              <span className="field-label">NCF, documento o Track ID</span>
              <input
                type="search"
                value={search}
                onChange={(event) => setSearch(event.target.value)}
                placeholder="Buscar documento"
              />
            </label>
            <button type="submit" className="btn btn-primary" disabled={loading || invalidRange}>
              <FiSearch aria-hidden="true" />
              {loading ? "Consultando…" : "Consultar"}
            </button>
          </form>
        }
        footer={
          <footer className="border-t border-border px-5 py-4 text-xs text-muted-foreground sm:px-6">
            <strong className="font-semibold text-foreground">{totalDocuments}</strong> documentos encontrados
          </footer>
        }
      >
        <NcfError message={error} />
        <NcfError
          message={invalidRange ? "La fecha inicial debe ser anterior o igual a la fecha final." : null}
        />
        <div className="overflow-x-auto">
          <table className="min-w-[950px] text-[13px]">
            <thead>
              <tr>
                <th scope="col">Documento</th>
                <th scope="col">Fecha</th>
                <th scope="col">NCF</th>
                <th scope="col">Origen</th>
                <th scope="col">Mensaje</th>
                <th scope="col">Estado DGII</th>
                <th scope="col" className="text-right">Acciones</th>
              </tr>
            </thead>
            <tbody>
              {documents.map((document) => (
                <tr key={`${document.idRegistro}-${document.trackId ?? "sin-track"}`}>
                  <td className="font-mono text-xs font-semibold text-primary">{document.documento}</td>
                  <td className="whitespace-nowrap">{formatDateTime(document.fecha)}</td>
                  <td className="font-mono text-xs">{document.encf}</td>
                  <td>{document.origen}</td>
                  <td>{document.mensaje || "—"}</td>
                  <td>
                    <span className={`badge ${statusBadge(document.estado)}`}>{document.estado}</span>
                  </td>
                  <td className="text-right">
                    {document.trackId ? (
                      <button
                        type="button"
                        className="btn-icon ml-auto"
                        aria-label={`Ver detalle de ${document.documento}`}
                        title="Ver detalle"
                        onClick={() => {
                          const trackId = document.trackId;
                          if (trackId) void loadDocument(trackId);
                        }}
                      >
                        <FiEye aria-hidden="true" />
                      </button>
                    ) : (
                      <span className="text-xs text-muted-foreground">Sin Track ID</span>
                    )}
                  </td>
                </tr>
              ))}
              {documents.length === 0 ? (
                <NcfEmptyRow
                  colSpan={7}
                  loading={loading}
                  message={
                    submittedSearch
                      ? `No se encontraron documentos para “${submittedSearch}”.`
                      : "No hay documentos para los filtros seleccionados."
                  }
                />
              ) : null}
            </tbody>
          </table>
        </div>
      </NcfPanel>

      <NcfError message={detailError} />
      {selectedDocument ? (
        <NcfPanel
          id="ncf-document-detail-title"
          title="Detalle del documento electrónico"
          description="Consulta de estado por Track ID; no incluye XML ni tokens."
          icon={FiInfo}
        >
          <dl className="grid gap-4 p-4 sm:grid-cols-2 lg:grid-cols-4">
            {[
              ["Documento", selectedDocument.documento],
              ["NCF", selectedDocument.encf],
              ["Track ID", selectedDocument.trackId],
              ["Estado", selectedDocument.estado],
              ["Fecha de firma", formatDateTime(selectedDocument.fechaFirma)],
              ["Recepción", formatDateTime(selectedDocument.fechaRecepcion)],
              ["Última actualización", formatDateTime(selectedDocument.fechaUltimaActualizacion)],
              ["Mensaje", selectedDocument.mensaje || "—"],
            ].map(([label, value]) => (
              <div key={label} className="min-w-0">
                <dt className="text-[11px] font-semibold uppercase tracking-wider text-muted-foreground">{label}</dt>
                <dd className="mt-1 break-all text-sm text-foreground">
                  {label === "Estado" && value ? (
                    <span className={`badge ${statusBadge(value)}`}>{value}</span>
                  ) : (
                    value || "—"
                  )}
                </dd>
              </div>
            ))}
          </dl>
        </NcfPanel>
      ) : null}
    </div>
  );
}

export default ConsultasDoc;
