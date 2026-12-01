import { Access } from "@/modules/security/PermissionAccess";
import { zodResolver } from "@hookform/resolvers/zod";
import { useForm, type FieldError } from "react-hook-form";
import { useNavigate, useParams } from "react-router-dom";
import {
  useEffect,
  useRef,
  useState,
  type CSSProperties,
  type ReactNode,
} from "react";
import { useShallow } from "zustand/react/shallow";
import {
  FiArrowLeft,
  FiBox,
  FiDollarSign,
  FiInfo,
  FiLayers,
  FiMapPin,
  FiPackage,
  FiSave,
  FiSearch,
  FiTag,
} from "react-icons/fi";

import { useInventoryStore } from "@/store/useInventoryStore";
import DialogDepartmen from "../Views/inventario/DialogDepartmen";
import DialogMarcas from "../Views/inventario/DialogMarcas";
import {
  newProductoInsert,
  type NewProductoValidaciones,
} from "@/schema/newProductoSchema";

const valoresVacios: NewProductoValidaciones = {
  despro: "",
  exipro: 0,
  cospro: 0,
  refpro: "",
  barpro: "",
  coduni: 0,
  codmar: 0,
  coddep: 0,
  maxpro: 0,
  minpro: 0,
  tippro: 0,
  codusu: 0,
  codsup: 0,
  locpro: "",
  itbpro: 0,
};

const moneda = new Intl.NumberFormat("es-DO", {
  style: "currency",
  currency: "DOP",
});

function Seccion({
  titulo,
  descripcion,
  icono,
  color,
  children,
}: {
  titulo: string;
  descripcion: string;
  icono: ReactNode;
  color: string;
  children: ReactNode;
}) {
  return (
    <section className="form-section shadow-[0_8px_24px_rgba(23,32,51,0.04)]">
      <header className="form-section-header">
        <span className={`form-section-icon ${color}`} aria-hidden="true">
          {icono}
        </span>
        <div>
          <h2 className="form-section-title">{titulo}</h2>
          <p className="form-section-hint">{descripcion}</p>
        </div>
      </header>
      <div className="form-grid">{children}</div>
    </section>
  );
}

function Campo({
  label,
  error,
  className = "",
  children,
}: {
  label: string;
  error?: FieldError;
  className?: string;
  children: ReactNode;
}) {
  return (
    <label className={`field ${className}`}>
      <span className="field-label">{label}</span>
      {children}
      {error ? <span className="field-error">{error.message}</span> : null}
    </label>
  );
}

function InsertProduct() {
  const navigate = useNavigate();
  const { operacion, id } = useParams();
  const productoId = Number(id);
  const esEdicion = operacion === "editar" && productoId > 0;

  const { guardarProducto, actualizarProducto, findById, product, loading, error } =
    useInventoryStore(
      useShallow((state) => ({
        guardarProducto: state.guardarProducto,
        actualizarProducto: state.actualizarProducto,
        findById: state.findById,
        product: state.product,
        loading: state.loading,
        error: state.error,
      })),
    );

  const {
    register,
    handleSubmit,
    reset,
    setValue,
    formState: { errors },
  } = useForm<NewProductoValidaciones>({
    resolver: zodResolver(newProductoInsert),
    defaultValues: valoresVacios,
  });

  const [marcaElegida, setMarcaSeleccionada] = useState<string | null>(null);
  const [departamentoElegido, setDepartamentoSeleccionado] = useState<
    string | null
  >(null);

  useEffect(() => {
    if (esEdicion) void findById(productoId).catch(() => undefined);
  }, [esEdicion, productoId, findById]);

  const productoActual = esEdicion && product?.codPro === productoId ? product : null;

  useEffect(() => {
    if (!productoActual) return;

    reset({
      despro: productoActual.desPro,
      exipro: productoActual.exiPro,
      cospro: productoActual.cosPro,
      refpro: productoActual.refPro,
      barpro: productoActual.barPro,
      coduni: productoActual.codUni,
      codmar: productoActual.codMar,
      coddep: productoActual.codDep,
      maxpro: productoActual.maxPro,
      minpro: productoActual.minPro,
      tippro: productoActual.tipPro,
      codusu: valoresVacios.codusu,
      codsup: productoActual.codSup,
      locpro: productoActual.locPro,
      itbpro: productoActual.itbPro,
    });
  }, [productoActual, reset]);

  const onSubmit = async (datos: NewProductoValidaciones) => {
    try {
      const producto = {
        desPro: datos.despro,
        exiPro: datos.exipro,
        cosPro: datos.cospro,
        refPro: datos.refpro ?? "",
        barPro: datos.barpro ?? "",
        codUni: datos.coduni,
        codMar: datos.codmar,
        codDep: datos.coddep,
        maxPro: datos.maxpro,
        minPro: datos.minpro,
        tipPro: datos.tippro,
        codUsu: datos.codusu,
        codSup: datos.codsup,
        locPro: datos.locpro ?? "",
        itbPro: datos.itbpro,
      };

      if (productoActual) {
        await actualizarProducto({ ...productoActual, ...producto });
        navigate("/inventario");
        return;
      }

      const saved = await guardarProducto(producto);

      if (!saved) return;

      navigate("/inventario");
    } catch (error) {
      console.error("No se pudo guardar el producto:", error);
    }
  };

  const marcaDialogRef = useRef<HTMLDialogElement>(null);
  const departmentDialogRef = useRef<HTMLDialogElement>(null);
  const onOpen = () => marcaDialogRef.current?.showModal();
  const onOpenDep = () => departmentDialogRef.current?.showModal();
  const onCloseMarca = () => marcaDialogRef.current?.close();
  const onCloseDepartment = () => departmentDialogRef.current?.close();

  const marcaSeleccionada = marcaElegida ?? productoActual?.desMar ?? "";
  const departamentoSeleccionado =
    departamentoElegido ?? productoActual?.desDep ?? "";
  const numero = { valueAsNumber: true } as const;
  const disponible = (productoActual?.exiPro ?? 0) > 0;

  return (
    <div className="mx-auto max-w-6xl space-y-4">
      <DialogMarcas
        dialogRef={marcaDialogRef}
        onClose={onCloseMarca}
        onSelect={(codigo, descripcion) => {
          setValue("codmar", codigo, { shouldDirty: true, shouldValidate: true });
          setMarcaSeleccionada(descripcion);
          onCloseMarca();
        }}
      />
      <DialogDepartmen
        dialogRef={departmentDialogRef}
        onClose={onCloseDepartment}
        onSelect={(codigo, descripcion) => {
          setValue("coddep", codigo, { shouldDirty: true, shouldValidate: true });
          setDepartamentoSeleccionado(descripcion);
          onCloseDepartment();
        }}
      />

      <header className="relative overflow-hidden rounded-2xl border border-border bg-card shadow-[0_8px_24px_rgba(23,32,51,0.05)]">
        <div
          className="absolute inset-x-0 top-0 h-1 bg-linear-to-r from-primary via-violet-500 to-cyan-500"
          aria-hidden="true"
        />
        <div className="flex flex-col gap-4 p-5 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex min-w-0 items-center gap-4">
            <button
              type="button"
              className="btn-icon size-10! shrink-0"
              onClick={() => navigate("/inventario")}
              aria-label="Volver a productos"
              title="Volver"
            >
              <FiArrowLeft aria-hidden="true" />
            </button>
            <span className="grid size-12 shrink-0 place-items-center rounded-2xl bg-linear-to-br from-primary to-violet-500 text-xl text-white shadow-lg shadow-primary/25">
              <FiPackage aria-hidden="true" />
            </span>
            <div className="min-w-0">
              <p className="text-[10px] font-semibold uppercase tracking-[0.16em] text-primary">
                Inventario · {esEdicion ? "Editar producto" : "Nuevo producto"}
              </p>
              <h1 className="mt-0.5 truncate text-xl font-semibold tracking-[-0.03em] sm:text-[1.4rem]">
                {productoActual?.desPro ?? (esEdicion ? "Cargando producto..." : "Nuevo producto")}
              </h1>
              {productoActual ? (
                <p className="mt-0.5 text-[13px] text-muted-foreground">
                  Código <span className="font-mono">{productoActual.codPro}</span>
                  {productoActual.desDep ? ` · ${productoActual.desDep}` : ""}
                  {productoActual.desMar ? ` · ${productoActual.desMar}` : ""}
                </p>
              ) : (
                <p className="mt-0.5 text-[13px] text-muted-foreground">
                  Completa los datos para registrar el producto en el inventario.
                </p>
              )}
            </div>
          </div>
          {productoActual ? (
            <span className={`badge self-start sm:self-center ${disponible ? "badge-success" : "badge-danger"}`}>
              {disponible ? "Disponible" : "Agotado"}
            </span>
          ) : null}
        </div>

        {productoActual ? (
          <dl className="kpi-grid border-t border-border bg-background/60 p-4">
            <div className="kpi-card">
              <dt>
                <FiLayers aria-hidden="true" />
                Existencia
              </dt>
              <dd>
                {productoActual.exiPro}{" "}
                <span className="text-sm font-medium text-muted-foreground">
                  {productoActual.abrUni}
                </span>
              </dd>
            </div>
            <div className="kpi-card" style={{ "--kpi-accent": "#059669" } as CSSProperties}>
              <dt>
                <FiDollarSign aria-hidden="true" />
                Costo
              </dt>
              <dd>{moneda.format(productoActual.cosPro)}</dd>
            </div>
            <div className="kpi-card" style={{ "--kpi-accent": "#0284c7" } as CSSProperties}>
              <dt>
                <FiTag aria-hidden="true" />
                Precio contado
              </dt>
              <dd>{moneda.format(productoActual.preCon)}</dd>
            </div>
            <div className="kpi-card" style={{ "--kpi-accent": "#d97706" } as CSSProperties}>
              <dt>
                <FiBox aria-hidden="true" />
                Mín. / Máx.
              </dt>
              <dd>
                {productoActual.minPro} / {productoActual.maxPro}
              </dd>
            </div>
          </dl>
        ) : null}
      </header>

      {error && (
        <p className="empleados-error" role="alert">
          {error}
        </p>
      )}

      <form onSubmit={handleSubmit(onSubmit)} className="space-y-4">
        <Seccion
          titulo="Información general"
          descripcion="Cómo se identifica el producto."
          icono={<FiInfo />}
          color="bg-indigo-50 text-indigo-600"
        >
          <Campo label="Descripción" error={errors.despro} className="span-full">
            <input
              type="text"
              {...register("despro")}
              maxLength={200}
              placeholder="Ej. Aceite motor 10W40"
            />
          </Campo>
          <Campo label="Referencia" error={errors.refpro}>
            <input type="text" {...register("refpro")} maxLength={50} placeholder="Opcional" />
          </Campo>
          <Campo label="Código de barras" error={errors.barpro}>
            <input type="text" {...register("barpro")} maxLength={50} placeholder="Opcional" />
          </Campo>
          <Campo label="Tipo de producto" error={errors.tippro}>
            <input type="number" min="0" step="1" {...register("tippro", numero)} />
          </Campo>
        </Seccion>

        <Seccion
          titulo="Clasificación"
          descripcion="Unidad, marca, departamento y suplidor."
          icono={<FiTag />}
          color="bg-sky-50 text-sky-600"
        >
          <Campo label="Unidad" error={errors.coduni}>
            <input type="number" min="1" {...register("coduni", numero)} />
          </Campo>
          <Campo label="Marca" error={errors.codmar} className="span-2">
            <div className="field-lookup">
              <input type="number" min="1" {...register("codmar", numero)} />
              <input type="text" value={marcaSeleccionada} readOnly placeholder="Sin seleccionar" />
              <button
                type="button"
                className="btn-icon h-10! w-10!"
                onClick={onOpen}
                aria-label="Buscar marca"
                title="Buscar marca"
              >
                <FiSearch aria-hidden="true" />
              </button>
            </div>
          </Campo>
          <Campo label="Departamento" error={errors.coddep} className="span-2">
            <div className="field-lookup">
              <input type="number" min="1" {...register("coddep", numero)} />
              <input
                type="text"
                value={departamentoSeleccionado}
                readOnly
                placeholder="Sin seleccionar"
              />
              <button
                type="button"
                className="btn-icon h-10! w-10!"
                onClick={onOpenDep}
                aria-label="Buscar departamento"
                title="Buscar departamento"
              >
                <FiSearch aria-hidden="true" />
              </button>
            </div>
          </Campo>
          <Campo label="Suplidor" error={errors.codsup}>
            <input type="number" min="1" {...register("codsup", numero)} />
          </Campo>
        </Seccion>

        <Seccion
          titulo="Existencias y costos"
          descripcion="Cantidades, límites de reposición e impuestos."
          icono={<FiDollarSign />}
          color="bg-emerald-50 text-emerald-600"
        >
          <Campo label={esEdicion ? "Existencia" : "Existencia inicial"} error={errors.exipro}>
            <input type="number" step="0.01" min="0" {...register("exipro", numero)} />
          </Campo>
          <Campo label="Costo" error={errors.cospro}>
            <input type="number" step="0.01" min="0" {...register("cospro", numero)} />
          </Campo>
          <Campo label="ITBIS (%)" error={errors.itbpro}>
            <input type="number" min="0" step="1" placeholder="18" {...register("itbpro", numero)} />
          </Campo>
          <Campo label="Mínimo" error={errors.minpro}>
            <input type="number" min="0" step="1" {...register("minpro", numero)} />
          </Campo>
          <Campo label="Máximo" error={errors.maxpro}>
            <input type="number" min="0" step="1" {...register("maxpro", numero)} />
          </Campo>
        </Seccion>

        <Seccion
          titulo="Ubicación y registro"
          descripcion="Dónde se guarda el producto y quién lo registra."
          icono={<FiMapPin />}
          color="bg-amber-50 text-amber-600"
        >
          <Campo label="Ubicación" error={errors.locpro}>
            <input type="text" {...register("locpro")} maxLength={100} placeholder="Ej. A-01" />
          </Campo>
          <Campo label="Usuario" error={errors.codusu}>
            <input type="number" min="1" {...register("codusu", numero)} />
          </Campo>
        </Seccion>

        <div className="sticky bottom-0 flex justify-end gap-3 rounded-2xl border border-border bg-card/90 p-4 shadow-[0_-8px_24px_rgba(23,32,51,0.06)] backdrop-blur">
          <button
            type="button"
            className="btn btn-secondary"
            onClick={() => navigate(-1)}
            disabled={loading}
          >
            Cancelar
          </button>
          <Access capability="modify"><button type="submit" className="btn btn-primary" disabled={loading}>
            <FiSave aria-hidden="true" />
            {loading ? "Guardando..." : esEdicion ? "Guardar cambios" : "Guardar producto"}
          </button></Access>
        </div>
      </form>
    </div>
  );
}

export default InsertProduct;
