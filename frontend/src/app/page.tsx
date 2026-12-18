"use client";

import * as React from "react";
import Link from "next/link";
import { AppShell } from "@/components/layout/AppShell";
import { Card, CardHeader, CardTitle, CardContent } from "@/components/ui/card";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { getHealthStatus } from "@/lib/api-client";
import { formatVND, formatDateTimeVN } from "@/lib/formatters";
import type { HealthCheckData } from "@/types/api";
import {
  Activity,
  CheckCircle2,
  RefreshCw,
  BedDouble,
  Clock,
  ChevronRight,
  ExternalLink,
  Layers,
} from "lucide-react";

const sampleRooms = [
  {
    id: "1",
    roomNumber: "P.101",
    building: "Dãy A · Tầng 1",
    price: 2500000,
    status: "EMPTY" as const,
    statusText: "Phòng trống",
  },
  {
    id: "2",
    roomNumber: "P.102",
    building: "Dãy A · Tầng 1",
    price: 2800000,
    status: "OCCUPIED" as const,
    statusText: "Đang thuê",
    tenantName: "Nguyễn Văn A",
  },
  {
    id: "3",
    roomNumber: "P.201",
    building: "Dãy B · Tầng 2",
    price: 3000000,
    status: "DEPOSITED" as const,
    statusText: "Đã đặt cọc",
    depositDate: "Nhận phòng 20/11",
  },
  {
    id: "4",
    roomNumber: "P.202",
    building: "Dãy B · Tầng 2",
    price: 2600000,
    status: "MAINTENANCE" as const,
    statusText: "Đang bảo trì",
    note: "Đang sửa điều hòa",
  },
];

function getRoomStatusBadgeVariant(status: string) {
  switch (status) {
    case "EMPTY":
      return "success";
    case "OCCUPIED":
      return "info";
    case "DEPOSITED":
      return "warning";
    case "MAINTENANCE":
      return "destructive";
    default:
      return "default";
  }
}

export default function HomePage() {
  const [health, setHealth] = React.useState<HealthCheckData | null>(null);
  const [healthLoading, setHealthLoading] = React.useState(true);
  const [healthError, setHealthError] = React.useState<string | null>(null);
  const [currentTimeVN, setCurrentTimeVN] = React.useState<string>("");

  const checkHealth = React.useCallback(async () => {
    setHealthLoading(true);
    setHealthError(null);
    try {
      const response = await getHealthStatus();
      if (response.success && response.data) {
        setHealth(response.data);
      } else {
        setHealthError(response.message || "Không thể kết nối máy chủ.");
      }
    } catch {
      setHealthError("Máy chủ chưa phản hồi.");
      setHealth(null);
    } finally {
      setHealthLoading(false);
    }
  }, []);

  React.useEffect(() => {
    void checkHealth();
    setCurrentTimeVN(formatDateTimeVN(new Date()));
    const timer = setInterval(() => {
      setCurrentTimeVN(formatDateTimeVN(new Date()));
    }, 1000);
    return () => clearInterval(timer);
  }, [checkHealth]);

  return (
    <AppShell title="Trang chủ">
      <div className="space-y-6">
        {/* Banner */}
        <div className="rounded-2xl border border-primary/20 bg-gradient-to-r from-primary/10 via-background to-primary/5 p-5 sm:p-6">
          <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
            <h1 className="text-xl sm:text-2xl font-bold tracking-tight text-foreground">
              Hệ thống Quản lý Nhà trọ Mini
            </h1>
            <div className="flex flex-wrap gap-2">
              <Link href="/dashboard">
                <Button className="min-h-[44px] gap-2">
                  <span>Vào Bảng điều khiển</span>
                  <ChevronRight className="w-4 h-4" />
                </Button>
              </Link>
            </div>
          </div>
        </div>

        {/* Trạng thái hệ thống */}
        <Card className="border-border shadow-sm">
          <CardHeader className="pb-3">
            <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2">
              <div className="flex items-center gap-2">
                <Activity className="w-5 h-5 text-primary" />
                <CardTitle className="text-base sm:text-lg">Trạng thái máy chủ</CardTitle>
              </div>
              <Button
                variant="outline"
                size="sm"
                onClick={checkHealth}
                disabled={healthLoading}
                className="gap-2 min-h-[36px] w-fit"
              >
                <RefreshCw className={`w-3.5 h-3.5 ${healthLoading ? "animate-spin" : ""}`} />
                <span>Kiểm tra lại</span>
              </Button>
            </div>
          </CardHeader>
          <CardContent className="space-y-3">
            {healthLoading ? (
              <div className="flex items-center gap-3 p-3 rounded-lg bg-muted text-xs text-muted-foreground animate-pulse">
                <RefreshCw className="w-4 h-4 animate-spin text-primary" />
                <span>Đang kiểm tra kết nối...</span>
              </div>
            ) : health ? (
              <div className="p-4 rounded-xl border border-emerald-200 bg-emerald-50/50 dark:border-emerald-800 dark:bg-emerald-950/20 space-y-2">
                <div className="flex flex-wrap items-center gap-2">
                  <CheckCircle2 className="w-5 h-5 text-emerald-600" />
                  <span className="font-semibold text-sm text-emerald-700 dark:text-emerald-400">
                    Đang hoạt động
                  </span>
                  <div className="flex items-center gap-1.5 ml-auto">
                    <Badge variant="success">Trực tuyến</Badge>
                    <Badge variant={health.database === "Connected" ? "success" : "warning"}>
                      {health.database === "Connected" ? "Cơ sở dữ liệu sẵn sàng" : "Chờ cơ sở dữ liệu"}
                    </Badge>
                  </div>
                </div>
                <div className="flex flex-wrap items-center gap-x-6 gap-y-1 text-xs pt-1 text-emerald-900 dark:text-emerald-200 tabular-nums">
                  <span className="inline-flex items-center gap-1.5">
                    <Clock className="w-3.5 h-3.5" />
                    {currentTimeVN || health.serverTime}
                  </span>
                </div>
              </div>
            ) : (
              <div className="p-4 rounded-xl border border-amber-200 bg-amber-50/50 dark:border-amber-800 dark:bg-amber-950/20 flex items-center justify-between gap-2">
                <span className="font-semibold text-sm text-amber-800 dark:text-amber-300">
                  {healthError || "Máy chủ ngoại tuyến"}
                </span>
                <Badge variant="warning">Ngoại tuyến</Badge>
              </div>
            )}
          </CardContent>
        </Card>

        {/* Trạng thái phòng */}
        <div>
          <div className="flex items-center justify-between mb-3">
            <h2 className="text-lg font-bold tracking-tight text-foreground flex items-center gap-2">
              <BedDouble className="w-5 h-5 text-primary" />
              <span>Phòng trọ nổi bật</span>
            </h2>
            <Link href="/rooms" className="text-xs text-primary font-medium hover:underline inline-flex items-center gap-1">
              Xem tất cả <ChevronRight className="w-3.5 h-3.5" />
            </Link>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
            {sampleRooms.map((room) => (
              <Card key={room.id} className="relative overflow-hidden transition-all hover:border-primary/40 hover:shadow-sm">
                <CardHeader className="p-4 pb-2">
                  <div className="flex items-center justify-between">
                    <span className="text-base font-bold text-foreground">{room.roomNumber}</span>
                    <Badge variant={getRoomStatusBadgeVariant(room.status)}>
                      {room.statusText}
                    </Badge>
                  </div>
                  <div className="text-xs text-muted-foreground">{room.building}</div>
                </CardHeader>
                <CardContent className="p-4 pt-1 space-y-2">
                  <div className="text-base font-bold text-primary tabular-nums">
                    {formatVND(room.price)}
                    <span className="text-xs font-normal text-muted-foreground">/tháng</span>
                  </div>
                  <div className="text-xs text-muted-foreground border-t pt-2 min-h-[28px]">
                    {room.tenantName ? (
                      <strong className="text-foreground">{room.tenantName}</strong>
                    ) : room.depositDate ? (
                      <span className="text-amber-600 font-medium">{room.depositDate}</span>
                    ) : room.note ? (
                      <span className="text-rose-600 font-medium">{room.note}</span>
                    ) : (
                      <span className="text-emerald-600 font-medium">Sẵn sàng thuê</span>
                    )}
                  </div>
                </CardContent>
              </Card>
            ))}
          </div>
        </div>

        {/* Lối tắt phân hệ */}
        <Card className="border-border">
          <CardHeader className="pb-3">
            <div className="flex items-center gap-2">
              <Layers className="w-5 h-5 text-primary" />
              <CardTitle className="text-base sm:text-lg">Truy cập nhanh</CardTitle>
            </div>
          </CardHeader>
          <CardContent>
            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
              {[
                { href: "/rooms", label: "Phòng trống" },
                { href: "/login", label: "Đăng nhập" },
                { href: "/dashboard", label: "Quản trị" },
                { href: "/portal", label: "Cổng cư dân" },
              ].map((item) => (
                <Link key={item.href} href={item.href} className="block group">
                  <div className="p-4 rounded-xl border border-border bg-card group-hover:border-primary/50 group-hover:bg-primary/5 transition-all flex items-center justify-between">
                    <span className="font-semibold text-sm text-foreground">{item.label}</span>
                    <ExternalLink className="w-4 h-4 text-muted-foreground group-hover:text-primary transition-colors" />
                  </div>
                </Link>
              ))}
            </div>
          </CardContent>
        </Card>
      </div>
    </AppShell>
  );
}
