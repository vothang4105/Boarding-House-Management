"use client";

import * as React from "react";
import Link from "next/link";
import { useLiveQuery } from "dexie-react-hooks";
import {
  AlertTriangle,
  ArrowRight,
  BarChart3,
  BedDouble,
  Building2,
  CalendarClock,
  Eye,
  FileWarning,
  Loader2,
  Receipt,
  RefreshCw,
  Wallet,
  Wrench,
  Zap,
} from "lucide-react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import { ExpiringContractsBanner } from "@/components/contracts/ExpiringContractsBanner";
import { OverdueInvoicesBanner } from "@/components/invoices/OverdueInvoicesBanner";
import { OnScreenRemindersBanner } from "@/components/notifications/OnScreenRemindersBanner";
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
import { useAuth } from "@/providers/AuthProvider";
import {
  buildingsApi,
  contractsApi,
  dashboardApi,
  invoicesApi,
  reportsApi,
  ticketsApi,
} from "@/lib/api-client";
import { formatVND } from "@/lib/formatters";
import { db } from "@/lib/offline-db";
import type {
  BuildingItem,
  DashboardSummary,
  ExpiringContractSummary,
  OverdueInvoiceSummary,
  RevenueReport,
  TicketSummary,
} from "@/types/api";

function getCurrentVietnamMonth(): string {
  const parts = new Intl.DateTimeFormat("en-CA", {
    timeZone: "Asia/Ho_Chi_Minh",
    year: "numeric",
    month: "2-digit",
  }).formatToParts(new Date());
  const year = parts.find((p) => p.type === "year")?.value ?? "2027";
  const month = parts.find((p) => p.type === "month")?.value ?? "01";
  return `${year}-${month}`;
}

function buildRecentMonthOptions(
  anchorMonth: string,
  count = 12
): Array<{ value: string; label: string }> {
  const parts = anchorMonth.split("-").map(Number);
  const startYear = parts.length === 2 && Number.isFinite(parts[0]) ? parts[0] : 2027;
  const startMonth = parts.length === 2 && Number.isFinite(parts[1]) ? parts[1] : 1;

  const list: Array<{ value: string; label: string }> = [];
  for (let i = 0; i < count; i++) {
    const d = new Date(startYear, startMonth - 1 - i, 1);
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, "0");
    list.push({
      value: `${y}-${m}`,
      label: `Tháng ${m}/${y}`,
    });
  }
  return list;
}

export default function AdminDashboardPage() {
  const { user } = useAuth();
  const isOwner = user?.role === "OWNER";

  const [selectedBuildingId, setSelectedBuildingId] = React.useState("");
  const [billingMonth, setBillingMonth] = React.useState<string>("");
  const [summary, setSummary] = React.useState<DashboardSummary | null>(null);
  const [revenueReport, setRevenueReport] = React.useState<RevenueReport | null>(null);
  const [buildings, setBuildings] = React.useState<BuildingItem[]>([]);
  const [expiringContracts, setExpiringContracts] = React.useState<ExpiringContractSummary[]>([]);
  const [overdueInvoices, setOverdueInvoices] = React.useState<OverdueInvoiceSummary[]>([]);
  const [recentTickets, setRecentTickets] = React.useState<TicketSummary[]>([]);
  const [loading, setLoading] = React.useState(true);

  React.useEffect(() => {
    setBillingMonth((prev) => prev || getCurrentVietnamMonth());
  }, []);

  const loadDashboard = React.useCallback(async () => {
    if (!user) return;
    setLoading(true);
    try {
      const [buildingsRes, expiringRes, overdueRes, ticketsRes, summaryRes, revenueRes] =
        await Promise.all([
          buildingsApi.list().catch(() => null),
          contractsApi.getExpiringSoon(30).catch(() => null),
          invoicesApi.getOverdue().catch(() => null),
          ticketsApi.list({ page: 1, pageSize: 20 }).catch(() => null),
          isOwner
            ? dashboardApi
                .getSummary({
                  buildingId: selectedBuildingId || undefined,
                  billingMonth: billingMonth || undefined,
                })
                .catch(() => null)
            : Promise.resolve(null),
          isOwner
            ? reportsApi
                .getRevenue({
                  months: 12,
                  buildingId: selectedBuildingId || undefined,
                })
                .catch(() => null)
            : Promise.resolve(null),
        ]);

      if (buildingsRes?.success && buildingsRes.data) {
        setBuildings(buildingsRes.data);
      }
      if (expiringRes?.success && expiringRes.data) {
        setExpiringContracts(expiringRes.data);
      }
      if (overdueRes?.success && overdueRes.data) {
        setOverdueInvoices(overdueRes.data);
      }
      if (ticketsRes?.success && ticketsRes.data) {
        setRecentTickets(ticketsRes.data.items);
      }
      if (summaryRes?.success && summaryRes.data) {
        setSummary(summaryRes.data);
      }
      if (revenueRes?.success && revenueRes.data) {
        setRevenueReport(revenueRes.data);
      }
    } finally {
      setLoading(false);
    }
  }, [user, isOwner, selectedBuildingId, billingMonth]);

  React.useEffect(() => {
    void loadDashboard();
  }, [loadDashboard]);

  const offlineReadings = useLiveQuery(() => db.pendingElectricityReadings.toArray(), []);
  const pendingOfflineCount = React.useMemo(
    () =>
      offlineReadings?.filter(
        (r) => r.syncStatus === "PENDING" || r.syncStatus === "FAILED"
      ).length ?? 0,
    [offlineReadings]
  );

  // Số liệu vận hành thực tế cho Manager theo phạm vi dãy phụ trách
  const managerStats = React.useMemo(() => {
    const totalRooms = buildings.reduce((sum, b) => sum + b.activeRoomsCount, 0);
    const occupiedRooms = buildings.reduce((sum, b) => sum + b.occupiedRoomsCount, 0);
    const emptyRooms = buildings.reduce((sum, b) => sum + b.emptyRoomsCount, 0);
    const occupancyRate =
      totalRooms > 0 ? Math.round((occupiedRooms / totalRooms) * 1000) / 10 : 0;
    const overdueAmount = overdueInvoices.reduce((sum, i) => sum + i.totalAmount, 0);
    const openTickets = recentTickets.filter(
      (t) => t.status === "NEW" || t.status === "IN_PROGRESS"
    );
    const urgentTickets = openTickets.filter((t) => t.severity === "URGENT").length;

    return {
      totalRooms,
      occupiedRooms,
      emptyRooms,
      occupancyRate,
      overdueCount: overdueInvoices.length,
      overdueAmount,
      openTicketsCount: openTickets.length,
      urgentTicketsCount: urgentTickets,
    };
  }, [buildings, overdueInvoices, recentTickets]);

  const kpis = summary?.kpis;

  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER"]}>
      <AppShell title="Bảng điều khiển">
        <div className="space-y-6">
          {/* Header & Bộ lọc */}
          <div className="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-3">
            <h1 className="text-2xl font-bold tracking-tight text-foreground">
              Xin chào, {user?.fullName ?? "Quản trị viên"}
            </h1>

            <div className="flex flex-wrap items-center gap-2">
              {isOwner && (
                <>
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

                  <select
                    aria-label="Chọn kỳ doanh thu"
                    value={billingMonth}
                    onChange={(e) => setBillingMonth(e.target.value)}
                    className="h-10 rounded-lg border border-input bg-card px-3 text-sm text-foreground tabular-nums focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                  >
                    {buildRecentMonthOptions(getCurrentVietnamMonth(), 12).map((opt) => (
                      <option key={opt.value} value={opt.value}>
                        {opt.label}
                      </option>
                    ))}
                  </select>
                </>
              )}

              <Button
                type="button"
                variant="outline"
                size="icon"
                aria-label="Làm mới bảng điều khiển"
                onClick={() => void loadDashboard()}
                disabled={loading}
                className="h-10 w-10"
              >
                <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
              </Button>

              <Link href="/room-grid">
                <Button size="sm" className="min-h-[40px] gap-1.5">
                  <BedDouble className="h-4 w-4" />
                  Sơ đồ phòng
                </Button>
              </Link>
            </div>
          </div>

          {/* Khu vực Nhắc nhở Trực tiếp trên Màn hình */}
          <ExpiringContractsBanner items={expiringContracts} mode="staff" />
          <OverdueInvoicesBanner items={overdueInvoices} />
          <OnScreenRemindersBanner mode="staff" tickets={recentTickets} />

          {pendingOfflineCount > 0 && (
            <section
              aria-label="Nhắc nhở đồng bộ chỉ số điện"
              className="rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 flex flex-wrap items-center justify-between gap-3 text-sm"
            >
              <div className="flex items-center gap-2 font-semibold text-foreground tabular-nums">
                <Zap className="w-4 h-4 text-amber-600 shrink-0" />
                <span>{pendingOfflineCount} chỉ số điện đang chờ đồng bộ</span>
              </div>
              <Link href="/electricity">
                <Button size="sm" variant="outline" className="min-h-[38px] text-xs bg-white">
                  Đồng bộ ngay
                </Button>
              </Link>
            </section>
          )}

          {/* Nội dung chính theo Vai trò */}
          {isOwner ? (
            loading && !summary ? (
              <div className="rounded-xl border border-border bg-card py-16 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
                <Loader2 className="h-6 w-6 animate-spin text-primary" />
                <span>Đang tổng hợp số liệu...</span>
              </div>
            ) : (
              <>
                {/* 4 Thẻ KPI Chính (Dữ liệu thật) */}
                <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
                  {/* KPI 1: Tỷ lệ lấp đầy */}
                  <Link href="/room-grid" className="group block">
                    <Card className="h-full border-border transition-colors group-hover:border-primary/50">
                      <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                        <span className="text-xs font-medium text-muted-foreground">
                          Tỷ lệ lấp đầy
                        </span>
                        <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-teal-50 text-primary">
                          <BedDouble className="h-4 w-4" />
                        </div>
                      </CardHeader>
                      <CardContent className="p-4 pt-0 space-y-2">
                        <div className="text-2xl font-bold text-foreground tabular-nums">
                          {kpis?.occupancyRatePercent ?? 0}%
                        </div>
                        <div className="h-2 w-full rounded-full bg-secondary overflow-hidden">
                          <div
                            className="h-full rounded-full bg-primary transition-all"
                            style={{
                              width: `${Math.min(100, Math.max(0, kpis?.occupancyRatePercent ?? 0))}%`,
                            }}
                          />
                        </div>
                        <div className="flex items-center justify-between text-xs text-muted-foreground tabular-nums">
                          <span>
                            {kpis?.occupiedRooms ?? 0}/{kpis?.totalRooms ?? 0} đang thuê
                          </span>
                          <span className="text-emerald-700 font-medium">
                            {kpis?.emptyRooms ?? 0} trống
                          </span>
                        </div>
                      </CardContent>
                    </Card>
                  </Link>

                  {/* KPI 2: Doanh thu tháng */}
                  <Link href="/invoices" className="group block">
                    <Card className="h-full border-border transition-colors group-hover:border-primary/50">
                      <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                        <span className="text-xs font-medium text-muted-foreground">
                          Doanh thu kỳ {summary?.billingMonth ?? billingMonth}
                        </span>
                        <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-emerald-50 text-emerald-700">
                          <Wallet className="h-4 w-4" />
                        </div>
                      </CardHeader>
                      <CardContent className="p-4 pt-0 space-y-2">
                        <div className="text-2xl font-bold text-primary tabular-nums truncate">
                          {formatVND(kpis?.monthlyCollectedRevenue ?? 0)}
                        </div>
                        <div className="text-xs text-muted-foreground tabular-nums">
                          Dự thu: {formatVND(kpis?.monthlyExpectedRevenue ?? 0)}
                        </div>
                        <div>
                          <Badge variant="success" className="tabular-nums">
                            Đã thu {kpis?.collectionRatePercent ?? 0}%
                          </Badge>
                        </div>
                      </CardContent>
                    </Card>
                  </Link>

                  {/* KPI 3: Hóa đơn quá hạn */}
                  <Link href="/invoices" className="group block">
                    <Card className="h-full border-border transition-colors group-hover:border-primary/50">
                      <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                        <span className="text-xs font-medium text-muted-foreground">
                          Hóa đơn quá hạn
                        </span>
                        <div
                          className={`flex h-8 w-8 items-center justify-center rounded-lg ${
                            (kpis?.overdueInvoicesCount ?? 0) > 0
                              ? "bg-rose-50 text-rose-700"
                              : "bg-emerald-50 text-emerald-700"
                          }`}
                        >
                          <FileWarning className="h-4 w-4" />
                        </div>
                      </CardHeader>
                      <CardContent className="p-4 pt-0 space-y-2">
                        <div
                          className={`text-2xl font-bold tabular-nums ${
                            (kpis?.overdueInvoicesCount ?? 0) > 0
                              ? "text-rose-700"
                              : "text-foreground"
                          }`}
                        >
                          {kpis?.overdueInvoicesCount ?? 0} hóa đơn
                        </div>
                        <div className="text-xs text-muted-foreground tabular-nums">
                          Tổng công nợ:{" "}
                          <span className="font-semibold text-foreground">
                            {formatVND(kpis?.overdueTotalAmount ?? 0)}
                          </span>
                        </div>
                        <div>
                          {(kpis?.overdueInvoicesCount ?? 0) > 0 ? (
                            <Badge variant="destructive">Cần đôn đốc thu</Badge>
                          ) : (
                            <Badge variant="success">Không có nợ quá hạn</Badge>
                          )}
                        </div>
                      </CardContent>
                    </Card>
                  </Link>

                  {/* KPI 4: Sự cố đang mở */}
                  <Link href="/tickets" className="group block">
                    <Card className="h-full border-border transition-colors group-hover:border-primary/50">
                      <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                        <span className="text-xs font-medium text-muted-foreground">
                          Sự cố đang mở
                        </span>
                        <div
                          className={`flex h-8 w-8 items-center justify-center rounded-lg ${
                            (kpis?.urgentTicketsCount ?? 0) > 0
                              ? "bg-rose-50 text-rose-700"
                              : (kpis?.openTicketsCount ?? 0) > 0
                              ? "bg-amber-50 text-amber-700"
                              : "bg-emerald-50 text-emerald-700"
                          }`}
                        >
                          <Wrench className="h-4 w-4" />
                        </div>
                      </CardHeader>
                      <CardContent className="p-4 pt-0 space-y-2">
                        <div className="text-2xl font-bold text-foreground tabular-nums">
                          {kpis?.openTicketsCount ?? 0} phiếu
                        </div>
                        <div className="text-xs text-muted-foreground tabular-nums">
                          Khẩn cấp:{" "}
                          <span className="font-semibold text-foreground">
                            {kpis?.urgentTicketsCount ?? 0}
                          </span>
                        </div>
                        <div>
                          {(kpis?.urgentTicketsCount ?? 0) > 0 ? (
                            <Badge variant="destructive">Ưu tiên xử lý ngay</Badge>
                          ) : (kpis?.openTicketsCount ?? 0) > 0 ? (
                            <Badge variant="warning">Đang theo dõi</Badge>
                          ) : (
                            <Badge variant="success">Đã xử lý hết</Badge>
                          )}
                        </div>
                      </CardContent>
                    </Card>
                  </Link>
                </div>

                {/* Biểu đồ Doanh thu 12 tháng gần nhất */}
                <Card className="border-border">
                  <CardHeader className="pb-3 flex flex-row items-center justify-between gap-2">
                    <div className="flex items-center gap-2 min-w-0">
                      <BarChart3 className="h-4 w-4 text-primary shrink-0" />
                      <CardTitle className="text-base font-bold text-foreground truncate">
                        Doanh thu 12 tháng gần nhất
                      </CardTitle>
                    </div>
                    <Link href="/reports" className="shrink-0">
                      <Button variant="outline" size="sm" className="min-h-[36px] text-xs gap-1">
                        Báo cáo chi tiết
                        <ArrowRight className="h-3.5 w-3.5" />
                      </Button>
                    </Link>
                  </CardHeader>
                  <CardContent>
                    <RevenueBarChart series={revenueReport?.series ?? []} height={260} />
                  </CardContent>
                </Card>

                {/* Khối Việc cần xử lý ngay */}
                <Card className="border-border">
                  <CardHeader className="pb-3">
                    <CardTitle className="text-base font-bold text-foreground">
                      Việc cần xử lý ngay
                    </CardTitle>
                  </CardHeader>
                  <CardContent className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
                    <Link
                      href="/contracts"
                      className="flex items-center justify-between rounded-xl border border-border bg-background p-3.5 hover:border-primary/50 transition-colors"
                    >
                      <div className="flex items-center gap-3 min-w-0">
                        <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-amber-50 text-amber-700">
                          <CalendarClock className="h-4 w-4" />
                        </div>
                        <div className="min-w-0">
                          <div className="text-xs text-muted-foreground truncate">
                            HĐ sắp hết hạn
                          </div>
                          <div className="text-base font-bold text-foreground tabular-nums">
                            {summary?.expiringContractsIn30DaysCount ?? 0} hợp đồng
                          </div>
                        </div>
                      </div>
                      <ArrowRight className="h-4 w-4 text-muted-foreground shrink-0" />
                    </Link>

                    <Link
                      href="/room-grid"
                      className="flex items-center justify-between rounded-xl border border-border bg-background p-3.5 hover:border-primary/50 transition-colors"
                    >
                      <div className="flex items-center gap-3 min-w-0">
                        <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-blue-50 text-blue-700">
                          <Eye className="h-4 w-4" />
                        </div>
                        <div className="min-w-0">
                          <div className="text-xs text-muted-foreground truncate">
                            Đơn xem phòng
                          </div>
                          <div className="text-base font-bold text-foreground tabular-nums">
                            {summary?.pendingViewingRequestsCount ?? 0} chờ duyệt
                          </div>
                        </div>
                      </div>
                      <ArrowRight className="h-4 w-4 text-muted-foreground shrink-0" />
                    </Link>

                    <Link
                      href="/invoices"
                      className="flex items-center justify-between rounded-xl border border-border bg-background p-3.5 hover:border-primary/50 transition-colors"
                    >
                      <div className="flex items-center gap-3 min-w-0">
                        <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-rose-50 text-rose-700">
                          <Receipt className="h-4 w-4" />
                        </div>
                        <div className="min-w-0">
                          <div className="text-xs text-muted-foreground truncate">
                            Công nợ quá hạn
                          </div>
                          <div className="text-base font-bold text-foreground tabular-nums">
                            {kpis?.overdueInvoicesCount ?? 0} hóa đơn
                          </div>
                        </div>
                      </div>
                      <ArrowRight className="h-4 w-4 text-muted-foreground shrink-0" />
                    </Link>

                    <Link
                      href="/tickets"
                      className="flex items-center justify-between rounded-xl border border-border bg-background p-3.5 hover:border-primary/50 transition-colors"
                    >
                      <div className="flex items-center gap-3 min-w-0">
                        <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-teal-50 text-primary">
                          <AlertTriangle className="h-4 w-4" />
                        </div>
                        <div className="min-w-0">
                          <div className="text-xs text-muted-foreground truncate">
                            Sự cố bảo trì
                          </div>
                          <div className="text-base font-bold text-foreground tabular-nums">
                            {kpis?.openTicketsCount ?? 0} đang mở
                          </div>
                        </div>
                      </div>
                      <ArrowRight className="h-4 w-4 text-muted-foreground shrink-0" />
                    </Link>
                  </CardContent>
                </Card>

                {/* Tổng quan từng Dãy trọ */}
                {summary && summary.buildings.length > 0 && (
                  <Card className="border-border overflow-hidden">
                    <CardHeader className="pb-3 flex flex-row items-center justify-between gap-2">
                      <CardTitle className="text-base font-bold text-foreground flex items-center gap-2">
                        <Building2 className="h-4 w-4 text-primary" />
                        Tổng quan theo dãy trọ
                      </CardTitle>
                      <Link href="/buildings">
                        <Button variant="outline" size="sm" className="min-h-[36px] text-xs gap-1">
                          Quản lý dãy
                          <ArrowRight className="h-3.5 w-3.5" />
                        </Button>
                      </Link>
                    </CardHeader>

                    {/* Desktop Table */}
                    <div className="hidden md:block">
                      <Table>
                        <TableHeader>
                          <TableRow>
                            <TableHead>Dãy trọ</TableHead>
                            <TableHead>Lấp đầy</TableHead>
                            <TableHead>Phòng trống</TableHead>
                            <TableHead className="text-right">Doanh thu đã thu</TableHead>
                            <TableHead className="text-center">Quá hạn</TableHead>
                            <TableHead className="text-center">Sự cố mở</TableHead>
                          </TableRow>
                        </TableHeader>
                        <TableBody>
                          {summary.buildings.map((b) => (
                            <TableRow key={b.buildingId}>
                              <TableCell className="font-semibold text-foreground">
                                {b.buildingName}
                              </TableCell>
                              <TableCell className="tabular-nums">
                                <div className="flex items-center gap-2">
                                  <Badge variant="info">
                                    {b.occupancyRatePercent}%
                                  </Badge>
                                  <span className="text-xs text-muted-foreground">
                                    {b.occupiedRooms}/{b.totalRooms} phòng
                                  </span>
                                </div>
                              </TableCell>
                              <TableCell className="tabular-nums">
                                <Badge variant="success">{b.emptyRooms} trống</Badge>
                              </TableCell>
                              <TableCell className="text-right font-semibold text-primary tabular-nums">
                                {formatVND(b.monthlyCollectedRevenue)}
                              </TableCell>
                              <TableCell className="text-center tabular-nums">
                                {b.overdueInvoicesCount > 0 ? (
                                  <Badge variant="destructive">{b.overdueInvoicesCount}</Badge>
                                ) : (
                                  <span className="text-xs text-muted-foreground">0</span>
                                )}
                              </TableCell>
                              <TableCell className="text-center tabular-nums">
                                {b.openTicketsCount > 0 ? (
                                  <Badge variant="warning">{b.openTicketsCount}</Badge>
                                ) : (
                                  <span className="text-xs text-muted-foreground">0</span>
                                )}
                              </TableCell>
                            </TableRow>
                          ))}
                        </TableBody>
                      </Table>
                    </div>

                    {/* Mobile Cards (360px+) */}
                    <div className="md:hidden divide-y divide-border px-4 pb-3">
                      {summary.buildings.map((b) => (
                        <div key={b.buildingId} className="py-3 space-y-2 text-xs">
                          <div className="flex items-center justify-between gap-2">
                            <span className="font-bold text-sm text-foreground truncate">
                              {b.buildingName}
                            </span>
                            <Badge variant="info" className="tabular-nums shrink-0">
                              {b.occupancyRatePercent}% · {b.occupiedRooms}/{b.totalRooms}
                            </Badge>
                          </div>
                          <div className="flex flex-wrap items-center justify-between gap-2 tabular-nums">
                            <span className="font-semibold text-primary">
                              {formatVND(b.monthlyCollectedRevenue)}
                            </span>
                            <div className="flex items-center gap-1.5">
                              <Badge variant="success">{b.emptyRooms} trống</Badge>
                              {b.overdueInvoicesCount > 0 && (
                                <Badge variant="destructive">
                                  {b.overdueInvoicesCount} quá hạn
                                </Badge>
                              )}
                              {b.openTicketsCount > 0 && (
                                <Badge variant="warning">
                                  {b.openTicketsCount} sự cố
                                </Badge>
                              )}
                            </div>
                          </div>
                        </div>
                      ))}
                    </div>
                  </Card>
                )}
              </>
            )
          ) : (
            /* Chế độ Quản lý dãy — Dữ liệu thực tế theo phạm vi dãy phụ trách */
            <>
              <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
                <Link href="/room-grid" className="group block">
                  <Card className="h-full border-border transition-colors group-hover:border-primary/50">
                    <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                      <span className="text-xs font-medium text-muted-foreground">
                        Tỷ lệ lấp đầy dãy phụ trách
                      </span>
                      <BedDouble className="h-4 w-4 text-primary" />
                    </CardHeader>
                    <CardContent className="p-4 pt-0 space-y-1.5 tabular-nums">
                      <div className="text-2xl font-bold text-foreground">
                        {managerStats.occupancyRate}%
                      </div>
                      <div className="text-xs text-muted-foreground">
                        {managerStats.occupiedRooms}/{managerStats.totalRooms} đang thuê ·{" "}
                        {managerStats.emptyRooms} trống
                      </div>
                    </CardContent>
                  </Card>
                </Link>

                <Link href="/invoices" className="group block">
                  <Card className="h-full border-border transition-colors group-hover:border-primary/50">
                    <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                      <span className="text-xs font-medium text-muted-foreground">
                        Hóa đơn quá hạn
                      </span>
                      <FileWarning className="h-4 w-4 text-rose-600" />
                    </CardHeader>
                    <CardContent className="p-4 pt-0 space-y-1.5 tabular-nums">
                      <div className="text-2xl font-bold text-rose-700">
                        {managerStats.overdueCount} hóa đơn
                      </div>
                      <div className="text-xs text-muted-foreground">
                        Tổng nợ: {formatVND(managerStats.overdueAmount)}
                      </div>
                    </CardContent>
                  </Card>
                </Link>

                <Link href="/tickets" className="group block">
                  <Card className="h-full border-border transition-colors group-hover:border-primary/50">
                    <CardHeader className="p-4 pb-2 flex flex-row items-center justify-between space-y-0">
                      <span className="text-xs font-medium text-muted-foreground">
                        Sự cố đang mở
                      </span>
                      <Wrench className="h-4 w-4 text-amber-600" />
                    </CardHeader>
                    <CardContent className="p-4 pt-0 space-y-1.5 tabular-nums">
                      <div className="text-2xl font-bold text-foreground">
                        {managerStats.openTicketsCount} phiếu
                      </div>
                      <div className="text-xs text-muted-foreground">
                        Khẩn cấp: {managerStats.urgentTicketsCount}
                      </div>
                    </CardContent>
                  </Card>
                </Link>
              </div>

              <Card className="border-border">
                <CardHeader className="pb-3">
                  <CardTitle className="text-base font-bold text-foreground">
                    Lối tắt vận hành nhanh
                  </CardTitle>
                </CardHeader>
                <CardContent className="grid grid-cols-2 lg:grid-cols-4 gap-3">
                  <Link href="/room-grid">
                    <Button variant="outline" className="w-full min-h-[48px] justify-between">
                      <span className="inline-flex items-center gap-2">
                        <BedDouble className="h-4 w-4 text-primary" />
                        Sơ đồ phòng
                      </span>
                      <ArrowRight className="h-4 w-4" />
                    </Button>
                  </Link>
                  <Link href="/electricity">
                    <Button variant="outline" className="w-full min-h-[48px] justify-between">
                      <span className="inline-flex items-center gap-2">
                        <Zap className="h-4 w-4 text-amber-600" />
                        Ghi điện nước
                      </span>
                      <ArrowRight className="h-4 w-4" />
                    </Button>
                  </Link>
                  <Link href="/invoices">
                    <Button variant="outline" className="w-full min-h-[48px] justify-between">
                      <span className="inline-flex items-center gap-2">
                        <Receipt className="h-4 w-4 text-emerald-700" />
                        Hóa đơn
                      </span>
                      <ArrowRight className="h-4 w-4" />
                    </Button>
                  </Link>
                  <Link href="/tickets">
                    <Button variant="outline" className="w-full min-h-[48px] justify-between">
                      <span className="inline-flex items-center gap-2">
                        <Wrench className="h-4 w-4 text-rose-700" />
                        Sự cố
                      </span>
                      <ArrowRight className="h-4 w-4" />
                    </Button>
                  </Link>
                </CardContent>
              </Card>
            </>
          )}
        </div>
      </AppShell>
    </RoleGuard>
  );
}
