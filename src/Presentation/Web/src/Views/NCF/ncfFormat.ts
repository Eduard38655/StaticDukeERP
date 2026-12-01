export const currentPeriod = () => {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, "0")}`;
};

export const money = new Intl.NumberFormat("es-DO", {
  style: "currency",
  currency: "DOP",
});

export const formatDate = (value: Date | null) =>
  value === null || Number.isNaN(value.getTime())
    ? "—"
    : value.toLocaleDateString("es-DO");

export const formatDateTime = (value: Date | null) =>
  value === null || Number.isNaN(value.getTime())
    ? "—"
    : value.toLocaleString("es-DO");
