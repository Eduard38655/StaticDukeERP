import {
  Document,
  Page,
  Text,
  View,
  StyleSheet,
} from "@react-pdf/renderer";

interface Item {
  codpro: number;
  despro: string;
  canven: number;
  preven: number;
  mondes: number;
  monitb: number;
}

interface Cliente {
  codcli: number;
  nomcli: string;
  dircli: string;
  celcli: string;
  rnccli?: string;
}

interface Empleado {
  codEmp: number;
  nomemp: string;
  celemp: string;
}

interface Prefactura {
  numfac: number;
  factura: string;
  fecfac: string;
  reffac: string;

  subtot: number;
  totdes: number;
  totitb: number;
  totfac: number;

  cliente: Cliente;
  empleado: Empleado;
  items: Item[];
}

interface Props {
  prefactura: Prefactura;
}

const styles = StyleSheet.create({
  page: {
    padding: 30,
    fontSize: 10,
    fontFamily: "Helvetica",
  },

  header: {
    flexDirection: "row",
    justifyContent: "space-between",
    borderBottomWidth: 1,
    borderBottomColor: "#cccccc",
    paddingBottom: 10,
    marginBottom: 15,
  },

  logoContainer: {
    width: "60%",
  },

  logo: {
    width: 100,
    height: 50,
    objectFit: "contain",
    marginBottom: 5,
  },

  companyName: {
    fontSize: 18,
    fontWeight: "bold",
    marginBottom: 4,
  },

  companyInfo: {
    fontSize: 9,
    marginBottom: 2,
  },

  receiptInfo: {
    width: "35%",
    alignItems: "flex-end",
  },

  receiptTitle: {
    fontSize: 18,
    fontWeight: "bold",
    marginBottom: 8,
  },

  receiptText: {
    fontSize: 9,
    marginBottom: 3,
  },

  section: {
    marginBottom: 15,
  },

  sectionTitle: {
    fontSize: 11,
    fontWeight: "bold",
    backgroundColor: "#eeeeee",
    padding: 6,
    marginBottom: 8,
  },

  clientColumns: {
    flexDirection: "row",
    justifyContent: "space-between",
  },

  clientColumn: {
    width: "48%",
  },

  infoText: {
    marginBottom: 4,
    fontSize: 9,
  },

  table: {
    width: "100%",
    borderWidth: 1,
    borderColor: "#cccccc",
  },

  tableHeader: {
    flexDirection: "row",
    backgroundColor: "#eeeeee",
    borderBottomWidth: 1,
    borderBottomColor: "#cccccc",
  },

  tableRow: {
    flexDirection: "row",
    borderBottomWidth: 1,
    borderBottomColor: "#eeeeee",
  },

  cell: {
    padding: 5,
    fontSize: 8,
  },

  code: {
    width: "10%",
  },

  description: {
    width: "34%",
  },

  quantity: {
    width: "11%",
    textAlign: "right",
  },

  price: {
    width: "15%",
    textAlign: "right",
  },

  discount: {
    width: "14%",
    textAlign: "right",
  },

  total: {
    width: "16%",
    textAlign: "right",
  },

  totalsContainer: {
    marginTop: 15,
    alignItems: "flex-end",
  },

  totalRow: {
    flexDirection: "row",
    justifyContent: "space-between",
    width: 220,
    marginBottom: 5,
  },

  totalLabel: {
    fontSize: 10,
  },

  totalValue: {
    fontSize: 10,
  },

  grandTotal: {
    borderTopWidth: 1,
    borderTopColor: "#000000",
    paddingTop: 6,
    marginTop: 5,
  },

  grandTotalText: {
    fontSize: 13,
    fontWeight: "bold",
  },

  employeeSection: {
    marginTop: 20,
  },

  footer: {
    marginTop: 25,
    paddingTop: 10,
    borderTopWidth: 1,
    borderTopColor: "#cccccc",
    alignItems: "center",
  },

  footerText: {
    fontSize: 8,
    marginBottom: 3,
  },
});

const formatMoney = (value: number) => {
  return new Intl.NumberFormat("es-DO", {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(value);
};

const formatDate = (date: string) => {
  return new Intl.DateTimeFormat("es-DO", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
  }).format(new Date(date));
};

const PrefacturaPDF = ({ prefactura }: Props) => {
  return (
    <Document>
      <Page size="A4" style={styles.page}>
        <View style={styles.header}>
          <View style={styles.logoContainer}>
            {/**   <Image src="/logo.png" style={styles.logo} /> */}

            <Text style={styles.companyName}>DUKE ERP</Text>

            <Text style={styles.companyInfo}>
              Santiago de los Caballeros, República Dominicana
            </Text>

            <Text style={styles.companyInfo}>Tel: 809-555-0000</Text>

            <Text style={styles.companyInfo}>RNC: 101-00000-0</Text>
          </View>

          <View style={styles.receiptInfo}>
            <Text style={styles.receiptTitle}>RECIBO</Text>

            <Text style={styles.receiptText}>No. {prefactura.numfac}</Text>

            <Text style={styles.receiptText}>
              Factura: {prefactura.factura}
            </Text>

            <Text style={styles.receiptText}>
              Fecha: {formatDate(prefactura.fecfac)}
            </Text>

            <Text style={styles.receiptText}>
              Referencia: {prefactura.reffac}
            </Text>
          </View>
        </View>

        <View style={styles.section}>
          <Text style={styles.sectionTitle}>INFORMACIÓN DEL CLIENTE</Text>

          <View style={styles.clientColumns}>
            <View style={styles.clientColumn}>
              <Text style={styles.infoText}>
                Cliente: {prefactura.cliente.nomcli}
              </Text>

              <Text style={styles.infoText}>
                Código: {prefactura.cliente.codcli}
              </Text>

              <Text style={styles.infoText}>
                RNC: {prefactura.cliente.rnccli ?? "N/A"}
              </Text>
            </View>

            <View style={styles.clientColumn}>
              <Text style={styles.infoText}>
                Teléfono: {prefactura.cliente.celcli}
              </Text>

              <Text style={styles.infoText}>
                Dirección: {prefactura.cliente.dircli}
              </Text>
            </View>
          </View>
        </View>

        <View style={styles.section}>
          <Text style={styles.sectionTitle}>DETALLE DE PRODUCTOS</Text>

          <View style={styles.table}>
            {/* HEADER */}
            <View style={styles.tableHeader}>
              <Text style={[styles.cell, styles.code]}>Código</Text>

              <Text style={[styles.cell, styles.description]}>Descripción</Text>

              <Text style={[styles.cell, styles.quantity]}>Cant.</Text>

              <Text style={[styles.cell, styles.price]}>Precio</Text>

              <Text style={[styles.cell, styles.discount]}>Desc.</Text>

              <Text style={[styles.cell, styles.total]}>Total</Text>
            </View>

            {prefactura.items.map((item, index) => {
              const total =
                item.canven * item.preven - item.mondes + item.monitb;

              return (
                <View key={`${item.codpro}-${index}`} style={styles.tableRow}>
                  <Text style={[styles.cell, styles.code]}>{item.codpro}</Text>

                  <Text style={[styles.cell, styles.description]}>
                    {item.despro}
                  </Text>

                  <Text style={[styles.cell, styles.quantity]}>
                    {item.canven}
                  </Text>

                  <Text style={[styles.cell, styles.price]}>
                    RD$ {formatMoney(item.preven)}
                  </Text>

                  <Text style={[styles.cell, styles.discount]}>
                    RD$ {formatMoney(item.mondes)}
                  </Text>

                  <Text style={[styles.cell, styles.total]}>
                    RD$ {formatMoney(total)}
                  </Text>
                </View>
              );
            })}
          </View>
        </View>

        <View style={styles.totalsContainer}>
          <View style={styles.totalRow}>
            <Text style={styles.totalLabel}>Subtotal:</Text>

            <Text style={styles.totalValue}>
              RD$ {formatMoney(prefactura.subtot)}
            </Text>
          </View>

          <View style={styles.totalRow}>
            <Text style={styles.totalLabel}>Descuento:</Text>

            <Text style={styles.totalValue}>
              RD$ {formatMoney(prefactura.totdes)}
            </Text>
          </View>

          <View style={styles.totalRow}>
            <Text style={styles.totalLabel}>ITBIS:</Text>

            <Text style={styles.totalValue}>
              RD$ {formatMoney(prefactura.totitb)}
            </Text>
          </View>

          <View style={[styles.totalRow, styles.grandTotal]}>
            <Text style={styles.grandTotalText}>TOTAL:</Text>

            <Text style={styles.grandTotalText}>
              RD$ {formatMoney(prefactura.totfac)}
            </Text>
          </View>
        </View>

        <View style={styles.employeeSection}>
          <Text style={styles.sectionTitle}>INFORMACIÓN DEL EMPLEADO</Text>

          <Text style={styles.infoText}>
            Empleado: {prefactura.empleado.nomemp}
          </Text>

          <Text style={styles.infoText}>
            Código: {prefactura.empleado.codEmp}
          </Text>

          <Text style={styles.infoText}>
            Teléfono: {prefactura.empleado.celemp}
          </Text>
        </View>

        <View style={styles.footer}>
          <Text style={styles.footerText}>Gracias por su compra</Text>

          <Text style={styles.footerText}>Documento generado por DukeERP</Text>
        </View>
      </Page>
    </Document>
  );
};

export default PrefacturaPDF;
