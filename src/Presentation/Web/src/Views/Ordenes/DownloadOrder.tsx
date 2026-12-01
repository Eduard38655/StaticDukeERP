import { PDFDownloadLink } from "@react-pdf/renderer";
import { MdOutlineFileDownload } from "react-icons/md";
import { useOrderStore } from "@/store/useOrderStore";
import { useState } from "react";
import PrefacturaPDF from "./PrefacturaPDF";

interface Props {
  numfac: number;
}

interface DataPDF {
  numfac: number;
  factura: string;
  fecfac: string;
  reffac: string;
  subtot: number;
  totdes: number;
  totitb: number;
  totfac: number;

  cliente: {
    codcli: number;
    nomcli: string;
    dircli: string;
    celcli: string;
    rnccli?: string;
  };

  empleado: {
    codEmp: number;
    nomemp: string;
    celemp: string;
  };

  items: {
    codpro: number;
    despro: string;
    canven: number;
    preven: number;
    mondes: number;
    monitb: number;
  }[];
}

function DownloadPDF({ numfac }: Props) {
  const ObtenerOrderById = useOrderStore((state) => state.ObtenerOrderById);

  const [generando, setGenerando] = useState(false);
  const [dataPDF, setDataPDF] = useState<DataPDF | null>(null);

  const descargar = async () => {
    setGenerando(true);

    try {
      const response = await ObtenerOrderById(numfac);

      console.log("Respuesta:", response);

      if (!response || !response.data) {
        return;
      }

      const prefactura = response.data.prefactura;
      const cliente = response.data.cliente;
      const empleado = response.data.empleado;

      if (!prefactura || !cliente || !empleado) {
        throw new Error("La orden no contiene todos los datos requeridos para generar el PDF.");
      }

      const data = {
        numfac: prefactura.numfac,
        factura: prefactura.factura,
        fecfac: prefactura.fecfac.toISOString(),
        reffac: prefactura.reffac,

        subtot: prefactura.subtot,
        totdes: prefactura.totdes,
        totitb: prefactura.totitb,
        totfac: prefactura.totfac,

        cliente,
        empleado,
        items: response.data.detalles,
      };

      console.log("Datos para PDF:", data);

      setDataPDF(data);
    } catch (error) {
      console.error("Error generando PDF:", error);
    } finally {
      setGenerando(false);
    }
  };

  const buttonClass =
    "inline-grid size-9 place-items-center rounded-lg border border-border text-muted-foreground transition hover:border-primary/30 hover:bg-primary/5 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary active:bg-primary/10 disabled:cursor-not-allowed disabled:opacity-40 pointer-coarse:size-11";

  if (!dataPDF) {
    return (
      <button
        type="button"
        onClick={descargar}
        disabled={generando}
        className={buttonClass}
        aria-label={`Descargar comprobante de la factura ${numfac}`}
        title="Descargar"
      >
        {generando ? (
          <span className="text-[10px] font-medium">…</span>
        ) : (
          <MdOutlineFileDownload aria-hidden="true" />
        )}
      </button>
    );
  }

  return (
    <PDFDownloadLink
      document={<PrefacturaPDF prefactura={dataPDF} />}
      fileName={`prefactura-${dataPDF.numfac}.pdf`}
      className={buttonClass}
      aria-label={`Descargar comprobante de la factura ${numfac}`}
      title="Descargar"
    >
      {({ loading }) =>
        loading ? (
          <span className="text-[10px] font-medium">…</span>
        ) : (
          <MdOutlineFileDownload aria-hidden="true" />
        )
      }
    </PDFDownloadLink>
  );
}

export default DownloadPDF;
