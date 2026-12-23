"use client";

import * as React from "react";
import {
  AlertTriangle,
  Award,
  BarChart3,
  Loader2,
  RefreshCw,
  TrendingUp,
  Wallet,
} from "lucide-react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import { RevenueBarChart } from "@/components/reports/RevenueBarChart";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { buildingsApi, reportsApi } from "@/lib/api-client";
import { formatVND } from "@/lib/formatters";
import type { BuildingItem, RevenueReport } from "@/types/api";

function ReportsContent() {
  const [buildings, setBuildings] = React.useState<BuildingItem[]>([]);
  const [selectedBuildingId, setSelectedBuildingId] = React.useState("");
  const [months, setMonths] = React.useState<number>(12);
  const [report, setReport] = React.useState<RevenueReport | null>(null);
  const [loading, setLoading] = React.useState(true);

  const loadData = React.useCallback(async () => {
    setLoading(true);
    try {
      const [buildingsRes, revenueRes] = await Promise.all([
        buildingsApi.list().catch(() => null),
        reportsApi
          .getRevenue({
            months,
            buildingId: selectedBuildingId || undefined,
          })
          .catch(() => null),
      ]);

      if (buildingsRes?.success && buildingsRes.data) {
        setBuildings(buildingsRes.data);
      }
      if (revenueRes?.success && revenueRes.data) {
        setReport(revenueRes.data);
      }
    } finally {
      setLoading(false);
    }
  }, [months, selectedBuildingId]);

  React.useEffect(() => {
    void loadData();
  }, [loadData]);

  const seriesReversed = React.useMemo(
    () => (report?.series ? [...report.series].reverse() : []),
    [report?.series]
  );

  return (
    <AppShell title="Báo cáo & Thống kê">
      <div className="space-y-6">
        {/* Header & Bộ lọc */}
        <div className="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-3">
          <h1 className="text-2xl font-bold tracking-tight text-foreground">
            Báo cáo doanh thu
          </h1>

          <div className="flex flex-wrap items-center gap-2">
            <select
              aria-label="Lọc theo dãy trọ"
              value={selectedBuildingId}
              onChange={(e) => setSelectedBuildingId(e.target.value)}
              className="h-10 rounded-lg border border-input bg-card px-3 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
            >
              <option value="">Tất cả dãy trọ</option>
              {buildings.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.name}
                </option>
              ))}
            </select>

            <div className="inline-flex items-center rounded-lg border border-border bg-card p-1">
              {[6, 12].map((period) => (
                <button
                  key={period}
                  type="button"
                  onClick={() => setMonths(period)}
                  className={`rounded-md px-3 py-1.5 text-xs font-semibold transition-colors min-h-[32px] tabular-nums ${
                    months === period
                      ? "bg-primary text-primary-foreground"
                      : "text-muted-foreground hover:text-foreground"
                  }`}
                >
                  {period} tháng
                </button>
              ))}
            </div>

            <Button
              type="button"
              variant="outline"
              size="icon"
              aria-label="Làm mới báo cáo"
              onClick={() => void loadData()}
              disabled={loading}
              className="h-10 w-10"
            >
              <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
            </Button>
          </div>
        </div>

        {/* 4 Thẻ Tổng hợp Lũy kế */}
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          <Card className="border-border">
            <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
              <span className="text-xs font-medium text-muted-foreground">
                Tổng đã thu {months} tháng
              </span>
              <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-teal-50 text-primary">
                <Wallet className="h-4 w-4" />
              </div>
            </CardHeader>
            <CardContent className="p-4 pt-0 space-y-1">
              <div className="text-2xl font-bold text-primary tabular-nums truncate">
                {formatVND(report?.totalCollected12Months ?? 0)}
              </div>
              <div className="text-xs text-muted-foreground tabular-nums">
                Dự thu: {formatVND(report?.totalExpected12Months ?? 0)}
              </div>
            </CardContent>
          </Card>

          <Card className="border-border">
            <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
              <span className="text-xs font-medium text-muted-foreground">
                Trung bình mỗi tháng
              </span>
              <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-blue-50 text-blue-700">
                <TrendingUp className="h-4 w-4" />
              </div>
            </CardHeader>
            <CardContent className="p-4 pt-0 space-y-1">
              <div className="text-2xl font-bold text-foreground tabular-nums truncate">
                {formatVND(report?.averageMonthlyRevenue ?? 0)}
              </div>
              <div className="text-xs text-muted-foreground">
                {report?.buildingName ?? "Toàn hệ thống"}
              </div>
            </CardContent>
          </Card>

          <Card className="border-border">
            <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
              <span className="text-xs font-medium text-muted-foreground">
                Quá hạn kỳ báo cáo
              </span>
              <div
                className={`flex h-8 w-8 items-center justify-center rounded-lg ${
                  (report?.totalOverdue12Months ?? 0) > 0
                    ? "bg-rose-50 text-rose-700"
                    : "bg-emerald-50 text-emerald-700"
                }`}
              >
                <AlertTriangle className="h-4 w-4" />
              </div>
            </CardHeader>
            <CardContent className="p-4 pt-0 space-y-1">
              <div
                className={`text-2xl font-bold tabular-nums truncate ${
                  (report?.totalOverdue12Months ?? 0) > 0
                    ? "text-rose-700"
                    : "text-foreground"
                }`}
              >
                {formatVND(report?.totalOverdue12Months ?? 0)}
              </div>
              <div>
                {(report?.totalOverdue12Months ?? 0) > 0 ? (
                  <Badge variant="destructive">Cần theo dõi thu nợ</Badge>
                ) : (
                  <Badge variant="success">Không có nợ quá hạn</Badge>
                )}
              </div>
            </CardContent>
          </Card>

          <Card className="border-border">
            <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
              <span className="text-xs font-medium text-muted-foreground">
                Tháng doanh thu cao nhất
              </span>
              <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-amber-50 text-amber-700">
                <Award className="h-4 w-4" />
              </div>
            </CardHeader>
            <CardContent className="p-4 pt-0 space-y-1">
              <div className="text-2xl font-bold text-foreground tabular-nums truncate">
                {report?.bestMonth ? formatVND(report.bestMonth.paidAmount) : "0₫"}
              </div>
              <div className="text-xs text-muted-foreground tabular-nums">
                {report?.bestMonth ? `Kỳ ${report.bestMonth.monthLabel}` : "Chưa phát sinh"}
              </div>
            </CardContent>
          </Card>
        </div>

        {/* Biểu đồ Cột Recharts */}
        <Card className="border-border">
          <CardHeader className="pb-3 flex flex-row items-center justify-between gap-2">
            <CardTitle className="text-base font-bold text-foreground flex items-center gap-2">
              <BarChart3 className="h-4 w-4 text-primary" />
              Biểu đồ doanh thu {months} tháng gần nhất
            </CardTitle>
            <Badge variant="default" className="tabular-nums">
              {report?.buildingName ?? "Tất cả dãy"}
            </Badge>
          </CardHeader>
          <CardContent>
            {loading && !report ? (
              <div className="h-[340px] flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
                <Loader2 className="h-6 w-6 animate-spin text-primary" />
                <span>Đang tải biểu đồ doanh thu...</span>
              </div>
            ) : (
              <RevenueBarChart series={report?.series ?? []} height={340} />
            )}
          </CardContent>
        </Card>

        {/* Bảng Đối soát Chi tiết Từng Tháng */}
        <Card className="border-border overflow-hidden">
          <CardHeader className="pb-3">
            <CardTitle className="text-base font-bold text-foreground">
              Chi tiết doanh thu từng tháng
            </CardTitle>
          </CardHeader>

          {/* Desktop Table */}
          <div className="hidden md:block">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Kỳ tháng</TableHead>
                  <TableHead className="text-right">Đã thu</TableHead>
                  <TableHead className="text-right">Chờ thu</TableHead>
                  <TableHead className="text-right">Quá hạn</TableHead>
                  <TableHead className="text-right">Tổng dự thu</TableHead>
                  <TableHead className="text-center">Số hóa đơn</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {seriesReversed.map((row) => (
                  <TableRow key={row.billingMonth}>
                    <TableCell className="font-semibold text-foreground tabular-nums">
                      Tháng {row.monthLabel}
                    </TableCell>
                    <TableCell className="text-right font-semibold text-primary tabular-nums">
                      {formatVND(row.paidAmount)}
                    </TableCell>
                    <TableCell className="text-right text-amber-700 tabular-nums">
                      {formatVND(row.pendingAmount)}
                    </TableCell>
                    <TableCell className="text-right text-rose-700 tabular-nums">
                      {formatVND(row.overdueAmount)}
                    </TableCell>
                    <TableCell className="text-right font-medium text-foreground tabular-nums">
                      {formatVND(row.expectedAmount)}
                    </TableCell>
                    <TableCell className="text-center tabular-nums">
                      <div className="inline-flex items-center gap-1.5">
                        <Badge variant="success">{row.paidCount} thu</Badge>
                        {row.unpaidCount > 0 && (
                          <Badge variant="warning">{row.unpaidCount} chưa thu</Badge>
                        )}
                      </div>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </div>

          {/* Mobile Cards (360px+) */}
          <div className="md:hidden divide-y divide-border px-4 pb-3">
            {seriesReversed.map((row) => (
              <div key={row.billingMonth} className="py-3 space-y-2 text-xs tabular-nums">
                <div className="flex items-center justify-between gap-2">
                  <span className="font-bold text-sm text-foreground">
                    Tháng {row.monthLabel}
                  </span>
                  <span className="font-bold text-primary">
                    {formatVND(row.paidAmount)}
                  </span>
                </div>
                <div className="flex flex-wrap items-center justify-between gap-2 text-muted-foreground">
                  <span>Dự thu: {formatVND(row.expectedAmount)}</span>
                  <div className="flex items-center gap-1.5">
                    {row.pendingAmount > 0 && (
                      <Badge variant="warning">Chờ: {formatVND(row.pendingAmount)}</Badge>
                    )}
                    {row.overdueAmount > 0 && (
                      <Badge variant="destructive">Trễ: {formatVND(row.overdueAmount)}</Badge>
                    )}
                    <Badge variant="success">{row.paidCount} thu</Badge>
                  </div>
                </div>
              </div>
            ))}
          </div>
        </Card>
      </div>
    </AppShell>
  );
}

export default function ReportsPage() {
  return (
    <RoleGuard allowedRoles={["OWNER"]}>
      <ReportsContent />
    </RoleGuard>
  );
}
