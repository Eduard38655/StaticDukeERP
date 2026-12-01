/**
 * Transferencias entre almacenes (INVPROTRANSFERENCIAS): sin código en invdbfprogramas; inferido, se autorizan con
 * 9 Ajustes de inventario (proceso) y 34 (consulta de ajustes), igual que la API.
 */
export const inventoryTransferRouteCodes: Record<string, number[]> = {
  "/inventario/transferencias": [9, 34],
  "/inventario/transferencias/imprimir": [34, 9],
};
