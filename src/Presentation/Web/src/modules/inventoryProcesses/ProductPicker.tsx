import { useCallback, useEffect, useState } from "react";
import { FiPlus } from "react-icons/fi";
import { SearchableSelect } from "@/components/ui/SearchableSelect";
import { getProductUnits, searchProducts, type Product, type ProductUnit } from "./processApi";
import { Field, buttonClass, inputClass } from "./ProcessUi";
import { errorMessage, formatQuantity } from "./processDraft";

/** Selector de producto + unidad con búsqueda asíncrona (SlimSelect) y hoja táctil en móvil/tableta. */
export function ProductPicker({ warehouseId, disabled, onAdd, lookups }: {
  warehouseId?: number; disabled?: boolean; onAdd: (product: Product, unit: ProductUnit) => void;
  /** Endpoints alternativos de búsqueda (p. ej. transferencias, autorizadas con otro código legacy). */
  lookups?: { searchProducts: typeof searchProducts; getProductUnits: typeof getProductUnits };
}) {
  const findProducts = lookups?.searchProducts ?? searchProducts;
  const findUnits = lookups?.getProductUnits ?? getProductUnits;
  const [products, setProducts] = useState<Product[]>([]);
  const [productId, setProductId] = useState("");
  const [units, setUnits] = useState<ProductUnit[]>([]);
  const [unitId, setUnitId] = useState("");
  const [loadingUnits, setLoadingUnits] = useState(false);
  const [error, setError] = useState("");
  const selected = products.find((product) => product.id === Number(productId)) ?? null;

  const search = useCallback(async (text: string, signal?: AbortSignal) => {
    try {
      const values = await findProducts(text, warehouseId, signal);
      if (signal?.aborted) return [];
      setProducts((current) => [...values, ...current.filter((item) => item.id === Number(productId) && !values.some((value) => value.id === item.id))]);
      return values.map((value) => ({
        value: String(value.id), text: `${value.id} · ${value.name}`,
        sheetLines: [value.reference ? `Ref. ${value.reference}` : "", `Existencia: ${formatQuantity(value.stock)}`].filter(Boolean),
      }));
    } catch (failure) {
      if (!signal?.aborted) setError(errorMessage(failure));
      return [];
    }
  }, [warehouseId, productId, findProducts]);

  useEffect(() => {
    if (!productId) return;
    const controller = new AbortController();
    findUnits(Number(productId), controller.signal).then((values) => {
      if (controller.signal.aborted) return;
      setUnits(values);
      const base = values.find((unit) => unit.factor === 1) ?? values[0];
      setUnitId(base ? String(base.unitId) : "");
      if (!values.length) setError("El producto no tiene unidades activas.");
    }).catch((failure: unknown) => { if (!controller.signal.aborted) setError(errorMessage(failure)); })
      .finally(() => { if (!controller.signal.aborted) setLoadingUnits(false); });
    return () => controller.abort();
  }, [productId, findUnits]);

  const choose = (value: string) => {
    if (value === productId) return;
    setError(""); setUnits([]); setUnitId(""); setLoadingUnits(Boolean(value)); setProductId(value);
  };

  const add = () => {
    const unit = units.find((item) => item.unitId === Number(unitId));
    if (!selected || !unit) { setError("Selecciona producto y unidad."); return; }
    onAdd(selected, unit);
    setProductId(""); setUnits([]); setUnitId("");
  };

  return <div className="grid gap-3 sm:grid-cols-[minmax(0,2fr)_minmax(8rem,1fr)_auto] sm:items-end">
    <Field label="Producto">
      <SearchableSelect label="Producto" placeholder="Buscar código, descripción o referencia" value={productId} disabled={disabled} onChange={choose}
        searchOptions={search} options={products.map((product) => ({ value: String(product.id), text: `${product.id} · ${product.name}` }))}
        sheet={{ title: "Buscar producto", searchPlaceholder: "Código, descripción o referencia", touch: true }} />
    </Field>
    <Field label="Unidad">
      {loadingUnits || !units.length ? <input aria-label="Unidad" disabled className={inputClass} placeholder={loadingUnits ? "Cargando…" : "Elige producto"} />
        : <SearchableSelect label="Unidad" placeholder="Unidad" value={unitId} onChange={setUnitId} disabled={disabled}
          options={units.map((unit) => ({ value: String(unit.unitId), text: `${unit.unitName} · factor ${formatQuantity(unit.factor)}` }))} />}
    </Field>
    <button type="button" className={buttonClass} disabled={disabled || !selected || !unitId} onClick={add}><FiPlus aria-hidden="true" />Agregar</button>
    {selected ? <p className="text-xs text-muted-foreground sm:col-span-3">Existencia en almacén: <strong>{formatQuantity(selected.stock)}</strong>{selected.taxed ? " · Grava ITBIS" : " · Exento"}</p> : null}
    {error ? <p className="text-sm text-red-600 sm:col-span-3" role="alert">{error}</p> : null}
  </div>;
}
