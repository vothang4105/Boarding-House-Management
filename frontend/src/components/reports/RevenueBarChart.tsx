"use client";

import * as React from "react";
import {
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import { BarChart3 } from "lucide-react";
import { formatVND } from "@/lib/formatters";
import type { RevenueMonthPoint } from "@/types/api";

interface RevenueBarChartProps {
  series: RevenueMonthPoint[];
  height?: number;
}

function formatCompactVndAxis(value: number): string {
  if (value === 0) return "0";
  if (value >= 1_000_000_000) {
    return `${(value / 1_000_000_000).toFixed(1).replace(/\.0$/, "")} tỷ`;
  }
  if (value >= 1_000_000) {
    return `${(value / 1_000_000).toFixed(1).replace(/\.0$/, "")} tr`;
  }
  if (value >= 1_000) {
    return `${Math.round(value / 1_000)}k`;
  }
  return String(value);
}

interface CustomTooltipPayloadItem {
  payload?: RevenueMonthPoint;
}

interface CustomTooltipProps {
  active?: boolean;
  payload?: CustomTooltipPayloadItem[];
}

function RevenueTooltip({ active, payload }: CustomTooltipProps) {
  const point = payload?.[0]?.payload;
  if (!active || !point) return null;

  return (
    <div className="rounded-xl border border-border bg-white px-3.5 py-2.5 shadow-md text-xs space-y-1.5 min-w-[200px]">
      <div className="font-bold text-foreground border-b border-border pb-1 tabular-nums">
        Tháng {point.monthLabel}
      </div>
      <div className="flex items-center justify-between gap-4 tabular-nums">
        <span className="inline-flex items-center gap-1.5 text-slate-600">
          <span className="h-2.5 w-2.5 rounded-xs bg-[#0F766E]" />
          Đã thu
        </span>
        <span className="font-bold text-teal-800">{formatVND(point.paidAmount)}</span>
      </div>
      <div className="flex items-center justify-between gap-4 tabular-nums">
        <span className="inline-flex items-center gap-1.5 text-slate-600">
          <span className="h-2.5 w-2.5 rounded-xs bg-[#F59E0B]" />
          Chờ thu
        </span>
        <span className="font-semibold text-amber-700">{formatVND(point.pendingAmount)}</span>
      </div>
      <div className="flex items-center justify-between gap-4 tabular-nums">
        <span className="inline-flex items-center gap-1.5 text-slate-600">
          <span className="h-2.5 w-2.5 rounded-xs bg-[#E11D48]" />
          Quá hạn
        </span>
        <span className="font-semibold text-rose-700">{formatVND(point.overdueAmount)}</span>
      </div>
      <div className="pt-1 border-t border-border flex items-center justify-between gap-4 text-[11px] text-muted-foreground tabular-nums">
        <span>Hóa đơn</span>
        <span>
          {point.paidCount} đã thu · {point.unpaidCount} chưa thu
        </span>
      </div>
    </div>
  );
}

export function RevenueBarChart({ series, height = 320 }: RevenueBarChartProps) {
  const hasAnyValue = React.useMemo(
    () => series.some((item) => item.expectedAmount > 0),
    [series]
  );

  if (series.length === 0 || !hasAnyValue) {
    return (
      <div
        className="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed border-border bg-muted/20 text-center px-4"
        style={{ height }}
      >
        <div className="flex h-11 w-11 items-center justify-center rounded-full bg-teal-50 text-primary">
          <BarChart3 className="h-5 w-5" />
        </div>
        <div className="text-sm font-semibold text-foreground">
          Chưa có dữ liệu doanh thu trong kỳ đã chọn
        </div>
      </div>
    );
  }

  return (
    <div className="w-full" style={{ height }}>
      <ResponsiveContainer width="100%" height="100%">
        <BarChart
          data={series}
          margin={{ top: 10, right: 12, left: 4, bottom: 4 }}
          barCategoryGap="24%"
        >
          <CartesianGrid strokeDasharray="3 3" vertical={false} stroke="#E2ECEA" />
          <XAxis
            dataKey="monthLabel"
            tick={{ fontSize: 11, fill: "#4C6563" }}
            axisLine={{ stroke: "#D9E4E2" }}
            tickLine={false}
          />
          <YAxis
            tickFormatter={formatCompactVndAxis}
            tick={{ fontSize: 11, fill: "#4C6563" }}
            axisLine={false}
            tickLine={false}
            width={56}
          />
          <Tooltip content={<RevenueTooltip />} cursor={{ fill: "#F0FDFA" }} />
          <Legend
            wrapperStyle={{ fontSize: 12, paddingTop: 8 }}
            iconType="square"
            iconSize={10}
          />
          <Bar
            dataKey="paidAmount"
            name="Đã thu"
            stackId="revenue"
            fill="#0F766E"
            radius={[0, 0, 0, 0]}
            maxBarSize={36}
          />
          <Bar
            dataKey="pendingAmount"
            name="Chờ thu"
            stackId="revenue"
            fill="#F59E0B"
            radius={[0, 0, 0, 0]}
            maxBarSize={36}
          />
          <Bar
            dataKey="overdueAmount"
            name="Quá hạn"
            stackId="revenue"
            fill="#E11D48"
            radius={[4, 4, 0, 0]}
            maxBarSize={36}
          />
        </BarChart>
      </ResponsiveContainer>
    </div>
  );
}
