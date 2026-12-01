import {
  ResponsiveContainer,
  AreaChart,
  Area,
  CartesianGrid,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";

import { useReportStore } from "@/store/useReportStore";

export default function Stadistics() {
  const chart = useReportStore((state) => state.chart);

  return (
    <div className="min-w-0 rounded-2xl border border-border bg-card p-3 shadow-sm sm:p-4" style={{ height: 350 }}>
      <ResponsiveContainer width="100%" height="100%">
        <AreaChart data={chart}>
          <CartesianGrid strokeDasharray="3 3" />

          <XAxis dataKey="label" />

          <YAxis />

          <Tooltip />

          <Area type="monotone" dataKey="total" />
        </AreaChart>
      </ResponsiveContainer>
    </div>
  );
}
