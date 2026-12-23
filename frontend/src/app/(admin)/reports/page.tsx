"use client";

import * as React from "react";
import Link from "next/link";
import axios from "axios";
import { toast } from "sonner";
import {
  AlertTriangle,
  ArrowRight,
  Award,
  BarChart3,
  BedDouble,
  Building2,
  Clock,
  Download,
  FileWarning,
  Loader2,
  Phone,
  RefreshCw,
  TrendingUp,
  Wallet,
} from "lucide-react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import { RevenueBarChart } from "@/components/reports/RevenueBarChart";
import { OccupancyTrendChart } from "@/components/reports/OccupancyTrendChart";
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
import { useAuth } from "@/providers/AuthProvider";
import { buildingsApi, reportsApi } from "@/lib/api-client";
import { formatVND } from "@/lib/formatters";
import type {
  ApiResponse,
  BuildingItem,
  ExportReportType,
  OccupancyReport,
  OverdueDebtsReport,
  RevenueReport,
} from "@/types/api";

function formatIsoDateVN(isoDate?: string | null): string {
  if (!isoDate) return "—";
  const parts = isoDate.split("-");
  if (parts.length !== 3) return isoDate;
  return `${parts[2]}/${parts[1]}/${parts[0]}`;
}

function ReportsContent() {
  const { user } = useAuth();
  const isOwner = user?.role === "OWNER";

  const [activeTab, setActiveTab] = React.useState<ExportReportType>(
    isOwner ? "revenue" : "overdue-debts"
  );
  const [buildings, setBuildings] = React.useState<BuildingItem[]>([]);
  const [selectedBuildingId, setSelectedBuildingId] = React.useState("");
  const [months, setMonths] = React.useState<number>(12);

  const [revenueReport, setRevenueReport] = React.useState<RevenueReport | null>(null);
  const [overdueReport, setOverdueReport] = React.useState<OverdueDebtsReport | null>(null);
  const [occupancyReport, setOccupancyReport] = React.useState<OccupancyReport | null>(null);
  const [loading, setLoading] = React.useState(true);
  const [exporting, setExporting] = React.useState(false);

  React.useEffect(() => {
    if (!isOwner && activeTab !== "overdue-debts") {
      setActiveTab("overdue-debts");
    }
  }, [isOwner, activeTab]);

  const loadData = React.useCallback(async () => {
    if (!user) return;
    setLoading(true);
    try {
      const buildingFilter = selectedBuildingId || undefined;
      const [buildingsRes, overdueRes, revenueRes, occupancyRes] = await Promise.all([
        buildingsApi.list().catch(() => null),
        reportsApi.getOverdueDebts(buildingFilter).catch(() => null),
        isOwner
          ? reportsApi.getRevenue({ months, buildingId: buildingFilter }).catch(() => null)
          : Promise.resolve(null),
        isOwner
          ? reportsApi.getOccupancy({ months, buildingId: buildingFilter }).catch(() => null)
          : Promise.resolve(null),
      ]);

      if (buildingsRes?.success && buildingsRes.data) {
        setBuildings(buildingsRes.data);
      }
      if (overdueRes?.success && overdueRes.data) {
        setOverdueReport(overdueRes.data);
      }
      if (revenueRes?.success && revenueRes.data) {
        setRevenueReport(revenueRes.data);
      }
      if (occupancyRes?.success && occupancyRes.data) {
        setOccupancyReport(occupancyRes.data);
      }
    } finally {
      setLoading(false);
    }
  }, [user, isOwner, months, selectedBuildingId]);

  React.useEffect(() => {
    void loadData();
  }, [loadData]);

  const handleExportExcel = async () => {
    if (!isOwner) return;
    setExporting(true);
    try {
      const { fileName, blob } = await reportsApi.downloadExcel({
        reportType: activeTab,
        months,
        buildingId: selectedBuildingId || undefined,
      });
      const objectUrl = window.URL.createObjectURL(blob);
      const anchor = document.createElement("a");
      anchor.href = objectUrl;
      anchor.download = fileName;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      window.URL.revokeObjectURL(objectUrl);
      toast.success(`Đã xuất tệp ${fileName}`);
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể xuất tệp báo cáo Excel.");
      } else {
        toast.error("Không thể xuất tệp báo cáo Excel.");
      }
    } finally {
      setExporting(false);
    }
  };

  const seriesReversed = React.useMemo(
    () => (revenueReport?.series ? [...revenueReport.series].reverse() : []),
    [revenueReport?.series]
  );

  const tabs: Array<{ id: ExportReportType; label: string; icon: React.ComponentType<{ className?: string }> }> =
    isOwner
      ? [
          { id: "revenue", label: "Doanh thu", icon: TrendingUp },
          { id: "overdue-debts", label: "Công nợ quá hạn", icon: FileWarning },
          { id: "occupancy", label: "Tỷ lệ lấp đầy", icon: BedDouble },
        ]
      : [{ id: "overdue-debts", label: "Công nợ quá hạn", icon: FileWarning }];

  return (
    <AppShell title="Báo cáo & Thống kê">
      <div className="space-y-6">
        {/* Header & Bộ lọc */}
        <div className="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-3">
          <h1 className="text-2xl font-bold tracking-tight text-foreground">
            {isOwner ? "Báo cáo & Thống kê" : "Báo cáo công nợ quá hạn"}
          </h1>

          <div className="flex flex-wrap items-center gap-2">
            {buildings.length > 0 && (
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
            )}

            {isOwner && activeTab !== "overdue-debts" && (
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
            )}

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

            {isOwner && (
              <Button
                type="button"
                onClick={() => void handleExportExcel()}
                disabled={exporting || loading}
                className="min-h-[40px] gap-1.5"
              >
                {exporting ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <Download className="h-4 w-4" />
                )}
                Xuất Excel
              </Button>
            )}
          </div>
        </div>

        {/* Thanh chuyển Tab cho Chủ trọ */}
        {tabs.length > 1 && (
          <div className="inline-flex flex-wrap items-center gap-1 rounded-xl border border-border bg-card p-1">
            {tabs.map((tab) => {
              const Icon = tab.icon;
              const isSelected = activeTab === tab.id;
              return (
                <button
                  key={tab.id}
                  type="button"
                  onClick={() => setActiveTab(tab.id)}
                  className={`inline-flex items-center gap-2 rounded-lg px-3.5 py-2 text-xs sm:text-sm font-semibold transition-colors min-h-[40px] ${
                    isSelected
                      ? "bg-primary text-primary-foreground shadow-xs"
                      : "text-muted-foreground hover:text-foreground hover:bg-muted"
                  }`}
                >
                  <Icon className="h-4 w-4" />
                  <span>{tab.label}</span>
                  {tab.id === "overdue-debts" && (overdueReport?.totalOverdueCount ?? 0) > 0 && (
                    <span
                      className={`rounded-full px-1.5 py-0.5 text-[11px] font-bold tabular-nums ${
                        isSelected
                          ? "bg-white/20 text-white"
                          : "bg-rose-50 text-rose-700 border border-rose-200"
                      }`}
                    >
                      {overdueReport?.totalOverdueCount}
                    </span>
                  )}
                </button>
              );
            })}
          </div>
        )}

        {/* TAB 1: DOANH THU (OWNER) */}
        {activeTab === "revenue" && isOwner && (
          <div className="space-y-6">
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
                    {formatVND(revenueReport?.totalCollected12Months ?? 0)}
                  </div>
                  <div className="text-xs text-muted-foreground tabular-nums">
                    Dự thu: {formatVND(revenueReport?.totalExpected12Months ?? 0)}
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
                    {formatVND(revenueReport?.averageMonthlyRevenue ?? 0)}
                  </div>
                  <div className="text-xs text-muted-foreground">
                    {revenueReport?.buildingName ?? "Toàn hệ thống"}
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
                      (revenueReport?.totalOverdue12Months ?? 0) > 0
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
                      (revenueReport?.totalOverdue12Months ?? 0) > 0
                        ? "text-rose-700"
                        : "text-foreground"
                    }`}
                  >
                    {formatVND(revenueReport?.totalOverdue12Months ?? 0)}
                  </div>
                  <div>
                    {(revenueReport?.totalOverdue12Months ?? 0) > 0 ? (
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
                    {revenueReport?.bestMonth
                      ? formatVND(revenueReport.bestMonth.paidAmount)
                      : "0₫"}
                  </div>
                  <div className="text-xs text-muted-foreground tabular-nums">
                    {revenueReport?.bestMonth
                      ? `Kỳ ${revenueReport.bestMonth.monthLabel}`
                      : "Chưa phát sinh"}
                  </div>
                </CardContent>
              </Card>
            </div>

            <Card className="border-border">
              <CardHeader className="pb-3 flex flex-row items-center justify-between gap-2">
                <CardTitle className="text-base font-bold text-foreground flex items-center gap-2">
                  <BarChart3 className="h-4 w-4 text-primary" />
                  Biểu đồ doanh thu {months} tháng gần nhất
                </CardTitle>
                <Badge variant="default" className="tabular-nums">
                  {revenueReport?.buildingName ?? "Tất cả dãy"}
                </Badge>
              </CardHeader>
              <CardContent>
                {loading && !revenueReport ? (
                  <div className="h-[340px] flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
                    <Loader2 className="h-6 w-6 animate-spin text-primary" />
                    <span>Đang tải biểu đồ doanh thu...</span>
                  </div>
                ) : (
                  <RevenueBarChart series={revenueReport?.series ?? []} height={340} />
                )}
              </CardContent>
            </Card>

            <Card className="border-border overflow-hidden">
              <CardHeader className="pb-3">
                <CardTitle className="text-base font-bold text-foreground">
                  Chi tiết doanh thu từng tháng
                </CardTitle>
              </CardHeader>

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
        )}

        {/* TAB 2: CÔNG NỢ QUÁ HẠN (OWNER & MANAGER BR-14) */}
        {activeTab === "overdue-debts" && (
          <div className="space-y-6">
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
              <Card className="border-border">
                <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                  <span className="text-xs font-medium text-muted-foreground">
                    Hóa đơn quá hạn
                  </span>
                  <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-rose-50 text-rose-700">
                    <FileWarning className="h-4 w-4" />
                  </div>
                </CardHeader>
                <CardContent className="p-4 pt-0">
                  <div className="text-2xl font-bold text-rose-700 tabular-nums">
                    {overdueReport?.totalOverdueCount ?? 0} hóa đơn
                  </div>
                </CardContent>
              </Card>

              <Card className="border-border">
                <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                  <span className="text-xs font-medium text-muted-foreground">
                    Tổng công nợ quá hạn
                  </span>
                  <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-amber-50 text-amber-700">
                    <Wallet className="h-4 w-4" />
                  </div>
                </CardHeader>
                <CardContent className="p-4 pt-0">
                  <div className="text-2xl font-bold text-foreground tabular-nums truncate">
                    {formatVND(overdueReport?.totalOverdueAmount ?? 0)}
                  </div>
                </CardContent>
              </Card>

              <Card className="border-border">
                <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                  <span className="text-xs font-medium text-muted-foreground">
                    Trễ hạn lâu nhất
                  </span>
                  <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-rose-50 text-rose-700">
                    <Clock className="h-4 w-4" />
                  </div>
                </CardHeader>
                <CardContent className="p-4 pt-0 space-y-1">
                  <div className="text-2xl font-bold text-foreground tabular-nums">
                    {overdueReport?.maxOverdueDays ?? 0} ngày
                  </div>
                  <div className="text-xs text-muted-foreground tabular-nums">
                    Trung bình: {overdueReport?.averageOverdueDays ?? 0} ngày
                  </div>
                </CardContent>
              </Card>
            </div>

            <Card className="border-border overflow-hidden">
              <CardHeader className="pb-3 flex flex-row items-center justify-between gap-2">
                <CardTitle className="text-base font-bold text-foreground">
                  Danh sách hóa đơn quá hạn
                </CardTitle>
                <Link href="/invoices">
                  <Button variant="outline" size="sm" className="min-h-[36px] text-xs gap-1">
                    Thu tiền ngay
                    <ArrowRight className="h-3.5 w-3.5" />
                  </Button>
                </Link>
              </CardHeader>

              {loading && !overdueReport ? (
                <div className="py-12 flex items-center justify-center gap-2 text-sm text-muted-foreground">
                  <Loader2 className="h-5 w-5 animate-spin text-primary" />
                  <span>Đang tải danh sách công nợ...</span>
                </div>
              ) : !overdueReport || overdueReport.items.length === 0 ? (
                <div className="py-12 px-4 text-center space-y-2">
                  <Badge variant="success">Không có hóa đơn quá hạn</Badge>
                </div>
              ) : (
                <>
                  <div className="hidden md:block">
                    <Table>
                      <TableHeader>
                        <TableRow>
                          <TableHead>Mã hóa đơn</TableHead>
                          <TableHead>Phòng &amp; Dãy</TableHead>
                          <TableHead>Khách thuê</TableHead>
                          <TableHead>Hạn đóng</TableHead>
                          <TableHead className="text-center">Số ngày trễ</TableHead>
                          <TableHead className="text-right">Số tiền nợ</TableHead>
                        </TableRow>
                      </TableHeader>
                      <TableBody>
                        {overdueReport.items.map((item) => (
                          <TableRow key={item.invoiceId}>
                            <TableCell className="font-mono text-xs font-semibold text-primary whitespace-nowrap">
                              <div>{item.invoiceCode}</div>
                              <div className="font-sans text-[11px] font-normal text-muted-foreground tabular-nums">
                                Kỳ {item.billingMonth}
                              </div>
                            </TableCell>
                            <TableCell className="whitespace-nowrap">
                              <div className="font-semibold text-foreground">
                                Phòng {item.roomNumber}
                              </div>
                              <div className="text-xs text-muted-foreground">
                                {item.buildingName}
                              </div>
                            </TableCell>
                            <TableCell>
                              <div className="font-medium text-foreground">{item.tenantName}</div>
                              <div className="text-xs text-muted-foreground inline-flex items-center gap-1 tabular-nums">
                                <Phone className="h-3 w-3" />
                                {item.tenantPhone}
                              </div>
                            </TableCell>
                            <TableCell className="text-xs text-muted-foreground tabular-nums whitespace-nowrap">
                              {formatIsoDateVN(item.dueDate)}
                            </TableCell>
                            <TableCell className="text-center whitespace-nowrap tabular-nums">
                              <Badge variant="destructive">Trễ {item.overdueDays} ngày</Badge>
                            </TableCell>
                            <TableCell className="text-right font-bold text-rose-700 tabular-nums whitespace-nowrap">
                              {formatVND(item.totalAmount)}
                            </TableCell>
                          </TableRow>
                        ))}
                      </TableBody>
                    </Table>
                  </div>

                  <div className="md:hidden divide-y divide-border px-4 pb-3">
                    {overdueReport.items.map((item) => (
                      <div key={item.invoiceId} className="py-3 space-y-2 text-xs">
                        <div className="flex items-center justify-between gap-2">
                          <span className="font-mono font-semibold text-primary">
                            {item.invoiceCode}
                          </span>
                          <Badge variant="destructive" className="tabular-nums">
                            Trễ {item.overdueDays} ngày
                          </Badge>
                        </div>
                        <div className="font-semibold text-sm text-foreground">
                          Phòng {item.roomNumber} · {item.buildingName}
                        </div>
                        <div className="flex items-center justify-between gap-2 tabular-nums">
                          <span className="text-muted-foreground">
                            {item.tenantName} · {item.tenantPhone}
                          </span>
                          <span className="font-bold text-rose-700">
                            {formatVND(item.totalAmount)}
                          </span>
                        </div>
                      </div>
                    ))}
                  </div>
                </>
              )}
            </Card>
          </div>
        )}

        {/* TAB 3: TỶ LỆ LẤP ĐẦY (OWNER) */}
        {activeTab === "occupancy" && isOwner && (
          <div className="space-y-6">
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
              <Card className="border-border">
                <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                  <span className="text-xs font-medium text-muted-foreground">
                    Tỷ lệ lấp đầy hiện tại
                  </span>
                  <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-teal-50 text-primary">
                    <BedDouble className="h-4 w-4" />
                  </div>
                </CardHeader>
                <CardContent className="p-4 pt-0 space-y-1.5 tabular-nums">
                  <div className="text-2xl font-bold text-primary">
                    {occupancyReport?.currentOccupancyRatePercent ?? 0}%
                  </div>
                  <div className="text-xs text-muted-foreground">
                    {occupancyReport?.occupiedRooms ?? 0}/{occupancyReport?.totalRooms ?? 0} phòng đang thuê
                  </div>
                </CardContent>
              </Card>

              <Card className="border-border">
                <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                  <span className="text-xs font-medium text-muted-foreground">
                    Phòng đang thuê
                  </span>
                  <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-blue-50 text-blue-700">
                    <Building2 className="h-4 w-4" />
                  </div>
                </CardHeader>
                <CardContent className="p-4 pt-0">
                  <div className="text-2xl font-bold text-blue-700 tabular-nums">
                    {occupancyReport?.occupiedRooms ?? 0} phòng
                  </div>
                </CardContent>
              </Card>

              <Card className="border-border">
                <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                  <span className="text-xs font-medium text-muted-foreground">
                    Phòng trống sẵn sàng
                  </span>
                  <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-emerald-50 text-emerald-700">
                    <BedDouble className="h-4 w-4" />
                  </div>
                </CardHeader>
                <CardContent className="p-4 pt-0">
                  <div className="text-2xl font-bold text-emerald-700 tabular-nums">
                    {occupancyReport?.emptyRooms ?? 0} phòng
                  </div>
                </CardContent>
              </Card>
            </div>

            <Card className="border-border">
              <CardHeader className="pb-3 flex flex-row items-center justify-between gap-2">
                <CardTitle className="text-base font-bold text-foreground">
                  Xu hướng tỷ lệ lấp đầy {months} tháng gần nhất
                </CardTitle>
                <Badge variant="default">
                  {occupancyReport?.buildingName ?? "Tất cả dãy"}
                </Badge>
              </CardHeader>
              <CardContent>
                <OccupancyTrendChart
                  series={occupancyReport?.monthlySeries ?? []}
                  height={300}
                />
              </CardContent>
            </Card>

            <Card className="border-border overflow-hidden">
              <CardHeader className="pb-3">
                <CardTitle className="text-base font-bold text-foreground">
                  Tỷ lệ lấp đầy theo từng dãy trọ
                </CardTitle>
              </CardHeader>

              <div className="hidden md:block">
                <Table>
                  <TableHeader>
                    <TableRow>
                      <TableHead>Dãy trọ</TableHead>
                      <TableHead className="text-center">Tổng phòng</TableHead>
                      <TableHead className="text-center">Đang thuê</TableHead>
                      <TableHead className="text-center">Trống</TableHead>
                      <TableHead className="text-center">Đặt cọc</TableHead>
                      <TableHead className="text-center">Bảo trì</TableHead>
                      <TableHead className="text-right">Tỷ lệ lấp đầy</TableHead>
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {(occupancyReport?.buildings ?? []).map((b) => (
                      <TableRow key={b.buildingId}>
                        <TableCell className="font-semibold text-foreground">
                          {b.buildingName}
                        </TableCell>
                        <TableCell className="text-center tabular-nums">
                          {b.totalRooms}
                        </TableCell>
                        <TableCell className="text-center tabular-nums">
                          <Badge variant="info">{b.occupiedRooms}</Badge>
                        </TableCell>
                        <TableCell className="text-center tabular-nums">
                          <Badge variant="success">{b.emptyRooms}</Badge>
                        </TableCell>
                        <TableCell className="text-center tabular-nums">
                          <Badge variant="warning">{b.depositedRooms}</Badge>
                        </TableCell>
                        <TableCell className="text-center tabular-nums">
                          <Badge variant="destructive">{b.maintenanceRooms}</Badge>
                        </TableCell>
                        <TableCell className="text-right font-bold text-primary tabular-nums">
                          {b.occupancyRatePercent}%
                        </TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </div>

              <div className="md:hidden divide-y divide-border px-4 pb-3">
                {(occupancyReport?.buildings ?? []).map((b) => (
                  <div key={b.buildingId} className="py-3 space-y-2 text-xs tabular-nums">
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-bold text-sm text-foreground">
                        {b.buildingName}
                      </span>
                      <Badge variant="default">{b.occupancyRatePercent}%</Badge>
                    </div>
                    <div className="flex flex-wrap items-center gap-1.5">
                      <Badge variant="info">Thuê: {b.occupiedRooms}</Badge>
                      <Badge variant="success">Trống: {b.emptyRooms}</Badge>
                      <Badge variant="warning">Cọc: {b.depositedRooms}</Badge>
                      <Badge variant="destructive">Sửa: {b.maintenanceRooms}</Badge>
                    </div>
                  </div>
                ))}
              </div>
            </Card>
          </div>
        )}
      </div>
    </AppShell>
  );
}

export default function ReportsPage() {
  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER"]}>
      <ReportsContent />
    </RoleGuard>
  );
}
