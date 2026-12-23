"use client";

import * as React from "react";
import Link from "next/link";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import { ExpiringContractsBanner } from "@/components/contracts/ExpiringContractsBanner";
import { OverdueInvoicesBanner } from "@/components/invoices/OverdueInvoicesBanner";
import { OnScreenRemindersBanner } from "@/components/notifications/OnScreenRemindersBanner";
import { useAuth } from "@/providers/AuthProvider";
import { contractsApi, invoicesApi, ticketsApi } from "@/lib/api-client";
import type {
  ExpiringContractSummary,
  OverdueInvoiceSummary,
  TicketSummary,
} from "@/types/api";
import { Card, CardHeader, CardTitle, CardDescription, CardContent } from "@/components/ui/card";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { formatVND } from "@/lib/formatters";
import { db, type PendingElectricityReading } from "@/lib/offline-db";
import { useLiveQuery } from "dexie-react-hooks";
import {
  TrendingUp,
  BedDouble,
  Receipt,
  Zap,
  PlusCircle,
  Database,
  ArrowLeft,
  CheckCircle2,
} from "lucide-react";

export default function AdminDashboardPage() {
  const { user } = useAuth();
  const [expiringContracts, setExpiringContracts] = React.useState<ExpiringContractSummary[]>([]);
  const [overdueInvoices, setOverdueInvoices] = React.useState<OverdueInvoiceSummary[]>([]);
  const [recentTickets, setRecentTickets] = React.useState<TicketSummary[]>([]);
  const [readingInput, setReadingInput] = React.useState({
    roomId: "p101",
    roomNumber: "P.101",
    month: "2026-11",
    oldIndex: 1250,
    newIndex: 1325,
  });

  React.useEffect(() => {
    let active = true;
    void contractsApi
      .getExpiringSoon(30)
      .then((res) => {
        if (active && res.success && res.data) {
          setExpiringContracts(res.data);
        }
      })
      .catch(() => {
        // Bỏ qua lỗi phụ khi tải danh sách nhắc hợp đồng
      });

    void invoicesApi
      .getOverdue()
      .then((res) => {
        if (active && res.success && res.data) {
          setOverdueInvoices(res.data);
        }
      })
      .catch(() => {
        // Bỏ qua lỗi phụ khi tải danh sách hóa đơn quá hạn
      });

    void ticketsApi
      .list({ page: 1, pageSize: 20 })
      .then((res) => {
        if (active && res.success && res.data) {
          setRecentTickets(res.data.items);
        }
      })
      .catch(() => {
        // Bỏ qua lỗi phụ khi tải danh sách nhắc sự cố
      });
    return () => {
      active = false;
    };
  }, []);

  const offlineReadings = useLiveQuery(() => db.pendingElectricityReadings.toArray(), []);

  const handleSaveOfflineReading = async (e: React.FormEvent) => {
    e.preventDefault();
    if (readingInput.newIndex < readingInput.oldIndex) {
      alert("Chỉ số mới không được nhỏ hơn chỉ số cũ!");
      return;
    }

    await db.saveReading({
      roomId: readingInput.roomId,
      roomNumber: readingInput.roomNumber,
      month: readingInput.month,
      oldIndex: Number(readingInput.oldIndex),
      newIndex: Number(readingInput.newIndex),
      recordedAt: new Date().toISOString(),
      syncStatus: "pending",
    });

    alert(`Đã lưu ngoại tuyến chỉ số điện phòng ${readingInput.roomNumber}.`);
  };

  const handleClearOfflineData = async () => {
    if (confirm("Xóa toàn bộ chỉ số điện lưu tạm?")) {
      await db.pendingElectricityReadings.clear();
    }
  };

  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER"]}>
      <AppShell title="Bảng điều khiển">
        <div className="space-y-6">
          <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
            <h1 className="text-2xl font-bold tracking-tight text-foreground">
              Xin chào, {user?.fullName ?? "Quản trị viên"}
            </h1>
            <Link href="/room-grid">
              <Button variant="outline" size="sm" className="gap-2 min-h-[40px]">
                <ArrowLeft className="w-4 h-4" /> Sơ đồ phòng
              </Button>
            </Link>
          </div>

          <ExpiringContractsBanner items={expiringContracts} mode="staff" />

          <OverdueInvoicesBanner items={overdueInvoices} />

          <OnScreenRemindersBanner mode="staff" tickets={recentTickets} />

          {offlineReadings && offlineReadings.some((r) => r.syncStatus === "PENDING" || r.syncStatus === "FAILED") && (
            <section
              aria-label="Nhắc nhở đồng bộ chỉ số điện"
              className="rounded-xl border border-amber-300 bg-amber-50/80 dark:border-amber-800 dark:bg-amber-950/25 px-4 py-3 flex flex-wrap items-center justify-between gap-3 text-sm"
            >
              <div className="flex items-center gap-2 font-semibold text-foreground">
                <Zap className="w-4 h-4 text-amber-600 shrink-0" />
                <span>
                  {
                    offlineReadings.filter(
                      (r) => r.syncStatus === "PENDING" || r.syncStatus === "FAILED"
                    ).length
                  }{" "}
                  chỉ số điện đang chờ đồng bộ
                </span>
              </div>
              <Link href="/electricity">
                <Button size="sm" variant="outline" className="min-h-[36px] text-xs bg-background">
                  Đồng bộ ngay
                </Button>
              </Link>
            </section>
          )}

          <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
            <Card>
              <CardHeader className="p-4 pb-2">
                <CardDescription className="text-xs">Doanh thu tháng</CardDescription>
                <CardTitle className="text-xl sm:text-2xl text-primary font-bold tabular-nums">
                  {formatVND(165000000)}
                </CardTitle>
              </CardHeader>
              <CardContent className="p-4 pt-0">
                <div className="text-xs text-emerald-600 flex items-center gap-1 font-medium tabular-nums">
                  <TrendingUp className="w-3.5 h-3.5" /> +8.5%
                </div>
              </CardContent>
            </Card>

            <Card>
              <CardHeader className="p-4 pb-2">
                <CardDescription className="text-xs">Tỷ lệ lấp đầy</CardDescription>
                <CardTitle className="text-xl sm:text-2xl font-bold tabular-nums">
                  92.5%
                </CardTitle>
              </CardHeader>
              <CardContent className="p-4 pt-0">
                <div className="text-xs text-muted-foreground tabular-nums">
                  59 / 64 phòng
                </div>
              </CardContent>
            </Card>

            <Card>
              <CardHeader className="p-4 pb-2">
                <CardDescription className="text-xs">Phòng trống</CardDescription>
                <CardTitle className="text-xl sm:text-2xl font-bold text-emerald-600 tabular-nums">
                  5 phòng
                </CardTitle>
              </CardHeader>
            </Card>

            <Card>
              <CardHeader className="p-4 pb-2">
                <CardDescription className="text-xs">Hóa đơn chờ thu</CardDescription>
                <CardTitle className="text-xl sm:text-2xl font-bold text-amber-600 tabular-nums">
                  12 hóa đơn
                </CardTitle>
              </CardHeader>
              <CardContent className="p-4 pt-0">
                <div className="text-xs text-rose-600 font-medium tabular-nums">
                  2 quá hạn
                </div>
              </CardContent>
            </Card>
          </div>

          <Card className="border-primary/20 shadow-sm">
            <CardHeader>
              <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2">
                <div className="flex items-center gap-2">
                  <Zap className="w-5 h-5 text-amber-500" />
                  <CardTitle className="text-base sm:text-lg">
                    Ghi chỉ số điện
                  </CardTitle>
                </div>
                <Badge variant="outline" className="gap-1 border-amber-300 bg-amber-50 text-amber-700 w-fit tabular-nums">
                  <Database className="w-3 h-3" />
                  {offlineReadings?.length || 0} chờ đồng bộ
                </Badge>
              </div>
            </CardHeader>

            <CardContent className="space-y-4">
              <form onSubmit={handleSaveOfflineReading} className="grid grid-cols-1 sm:grid-cols-4 gap-3">
                <div className="space-y-1">
                  <label className="text-xs font-medium">Số phòng</label>
                  <Input
                    value={readingInput.roomNumber}
                    onChange={(e) => setReadingInput({ ...readingInput, roomNumber: e.target.value })}
                    placeholder="P.101"
                    required
                  />
                </div>

                <div className="space-y-1">
                  <label className="text-xs font-medium">Chỉ số cũ</label>
                  <Input
                    type="number"
                    value={readingInput.oldIndex}
                    onChange={(e) => setReadingInput({ ...readingInput, oldIndex: Number(e.target.value) })}
                    required
                  />
                </div>

                <div className="space-y-1">
                  <label className="text-xs font-medium">Chỉ số mới</label>
                  <Input
                    type="number"
                    value={readingInput.newIndex}
                    onChange={(e) => setReadingInput({ ...readingInput, newIndex: Number(e.target.value) })}
                    required
                  />
                </div>

                <div className="flex items-end">
                  <Button type="submit" className="w-full gap-2 min-h-[44px]">
                    <PlusCircle className="w-4 h-4" /> Lưu chỉ số
                  </Button>
                </div>
              </form>

              <div className="rounded-lg border bg-muted/30 p-3 space-y-2">
                <div className="flex items-center justify-between text-xs font-medium text-foreground">
                  <span>Bản ghi lưu tạm</span>
                  {offlineReadings && offlineReadings.length > 0 && (
                    <button
                      type="button"
                      onClick={handleClearOfflineData}
                      className="text-destructive hover:underline text-xs"
                    >
                      Xóa tất cả
                    </button>
                  )}
                </div>

                {offlineReadings && offlineReadings.length > 0 ? (
                  <div className="divide-y divide-border">
                    {offlineReadings.map((reading: PendingElectricityReading) => (
                      <div key={reading.id} className="py-2 flex items-center justify-between text-xs">
                        <div className="tabular-nums">
                          <span className="font-bold text-foreground">{reading.roomNumber}</span>
                          <span className="text-muted-foreground ml-2">
                            {reading.oldIndex} &rarr; {reading.newIndex} kWh ·{" "}
                            <span className="font-semibold text-primary">
                              {reading.newIndex - reading.oldIndex} kWh
                            </span>
                          </span>
                        </div>
                        <Badge variant="outline" className="text-[11px] bg-background">
                          Chờ đồng bộ
                        </Badge>
                      </div>
                    ))}
                  </div>
                ) : (
                  <p className="text-xs text-muted-foreground py-1">Chưa có bản ghi.</p>
                )}
              </div>
            </CardContent>
          </Card>
        </div>
      </AppShell>
    </RoleGuard>
  );
}
