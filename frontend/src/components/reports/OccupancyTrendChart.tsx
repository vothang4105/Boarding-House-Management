"use client";

import * as React from "react";
import {
  Bar,
  BarChart,
  CartesianGrid,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import { BedDouble } from "lucide-react";
import type { MonthlyOccupancyPoint } from "@/types/api";

interface OccupancyTrendChartProps {
  series: MonthlyOccupancyPoint[];
  height?: number;
}

interface CustomTooltipPayloadItem {
  payload?: MonthlyOccupancyPoint;
}

interface CustomTooltipProps {
  active?: boolean;
  payload?: CustomTooltipPayloadItem[];
}

function OccupancyTooltip({ active, payload }: CustomTooltipProps) {
  const point = payload?.[0]?.payload;
  if (!active || !point) return null;

  return (
    <div className="rounded-xl border border-border bg-white px-3.5 py-2.5 shadow-md text-xs space-y-1 min-w-[180px]">
      <div className="font-bold text-foreground border-b border-border pb-1 tabular-nums">
        Tháng {point.monthLabel}
      </div>
      <div className="flex items-center justify-between gap-4 tabular-nums">
        <span className="text-slate-600">Tỷ lệ lấp đầy</span>
        <span className="font-bold text-primary">{point.occupancyRatePercent}%</span>
      </div>
      <div className="flex items-center justify-between gap-4 tabular-nums">
        <span className="text-slate-600">Phòng đang thuê</span>
        <span className="font-semibold text-foreground">
          {point.occupiedRooms}/{point.totalRooms} phòng
        </span>
      </div>
    </div>
  );
}

export function OccupancyTrendChart({
  series,
  height = 300,
}: OccupancyTrendChartProps) {
  if (series.length === 0 || series.every((s) => s.totalRooms === 0)) {
    return (
      <div
        className="flex flex-col items-center justify-center gap-2 rounded-xl border border-dashed border-border bg-muted/20 text-center px-4"
        style={{ height }}
      >
        <div className="flex h-11 w-11 items-center justify-center rounded-full bg-teal-50 text-primary">
          <BedDouble className="h-5 w-5" />
        </div>
        <div className="text-sm font-semibold text-foreground">
          Chưa có dữ liệu phòng để thống kê lấp đầy
        </div>
      </div>
    );
  }

  return (
    <div className="w-full" style={{ height }}>
      <ResponsiveContainer width="100%" height="100%">
        <BarChart
          data={series}
          margin={{ top: 10, right: 12, left: 0, bottom: 4 }}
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
            domain={[0, 100]}
            tickFormatter={(v: number) => `${v}%`}
            tick={{ fontSize: 11, fill: "#4C6563" }}
            axisLine={false}
            tickLine={false}
            width={44}
          />
          <Tooltip content={<OccupancyTooltip />} cursor={{ fill: "#F0FDFA" }} />
          <Bar
            dataKey="occupancyRatePercent"
            name="Tỷ lệ lấp đầy"
            fill="#0F766E"
            radius={[6, 6, 0, 0]}
            maxBarSize={36}
          />
        </BarChart>
      </ResponsiveContainer>
    </div>
  );
}
