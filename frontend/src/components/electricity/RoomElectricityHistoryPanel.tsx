"use client";

import * as React from "react";
import axios from "axios";
import { toast } from "sonner";
import {
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import {
  AlertTriangle,
  BarChart3,
  Eye,
  Loader2,
  Receipt,
  Zap,
} from "lucide-react";
import {
  FilePreviewModal,
  type PreviewFileItem,
} from "@/components/common/FilePreviewModal";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { electricityApi, resolveMediaUrl } from "@/lib/api-client";
import { formatVND } from "@/lib/formatters";
import type {
  ApiResponse,
  RoomElectricityHistory,
  RoomUtilityPreview,
} from "@/types/api";

interface RoomElectricityHistoryPanelProps {
  roomId: string;
  billingMonth?: string;
}

function formatShortMonth(billingMonth: string): string {
  const parts = billingMonth.split("-");
  if (parts.length !== 2) return billingMonth;
  return `${parts[1]}/${parts[0].slice(2)}`;
}

export function RoomElectricityHistoryPanel({
  roomId,
  billingMonth,
}: RoomElectricityHistoryPanelProps) {
  const [history, setHistory] = React.useState<RoomElectricityHistory | null>(null);
  const [preview, setPreview] = React.useState<RoomUtilityPreview | null>(null);
  const [loading, setLoading] = React.useState(true);
  const [openingPhotoId, setOpeningPhotoId] = React.useState<string | null>(null);
  const [modalOpen, setModalOpen] = React.useState(false);
  const [modalFiles, setModalFiles] = React.useState<PreviewFileItem[]>([]);

  React.useEffect(() => {
    let active = true;
    setLoading(true);
    void Promise.all([
      electricityApi.getRoomHistory(roomId, 12),
      electricityApi.getRoomUtilityPreview(roomId, billingMonth),
    ])
      .then(([historyRes, previewRes]) => {
        if (!active) return;
        if (historyRes.success && historyRes.data) {
          setHistory(historyRes.data);
        }
        if (previewRes.success && previewRes.data) {
          setPreview(previewRes.data);
        }
      })
      .catch((error) => {
        if (!active) return;
        if (axios.isAxiosError<ApiResponse<null>>(error)) {
          toast.error(error.response?.data?.message || "Không thể tải lịch sử điện của phòng.");
        } else {
          toast.error("Không thể tải lịch sử điện của phòng.");
        }
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [roomId, billingMonth]);

  const handleViewMeterPhoto = async (readingId: string, month: string) => {
    setOpeningPhotoId(readingId);
    try {
      const res = await electricityApi.getPhotoUrl(readingId);
      if (res.success && res.data?.signedPhotoUrl) {
        setModalFiles([
          {
            id: readingId,
            url: resolveMediaUrl(res.data.signedPhotoUrl),
            title: `Công tơ điện Phòng ${res.data.roomNumber} · ${month}`,
            type: "image",
          },
        ]);
        setModalOpen(true);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể mở ảnh công tơ.");
      } else {
        toast.error("Không thể mở ảnh công tơ.");
      }
    } finally {
      setOpeningPhotoId(null);
    }
  };

  if (loading) {
    return (
      <div className="rounded-xl border border-border bg-card py-12 flex flex-col items-center justify-center gap-2 text-xs text-muted-foreground">
        <Loader2 className="h-5 w-5 animate-spin text-primary" />
        Đang tải lịch sử điện và dự toán dịch vụ...
      </div>
    );
  }

  const chartData = (history?.items ?? []).map((item) => ({
    monthLabel: formatShortMonth(item.billingMonth),
    billingMonth: item.billingMonth,
    usageKwh: item.usageKwh,
    amount: item.amount,
    isAbnormal: item.isAbnormal,
  }));

  return (
    <div className="space-y-4">
      {/* Dự toán chi phí phòng & dịch vụ kỳ hiện tại */}
      {preview && (
        <div className="rounded-xl border border-border bg-card p-4 space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <Receipt className="h-4 w-4 text-primary" />
              <h3 className="text-sm font-bold text-foreground">
                Chi phí dự kiến kỳ {preview.billingMonth}
              </h3>
            </div>
            <Badge variant={preview.hasElectricityReading ? "success" : "outline"}>
              {preview.hasElectricityReading ? "Đã ghi số điện" : "Chưa ghi số điện"}
            </Badge>
          </div>

          <div className="divide-y divide-border text-xs tabular-nums">
            <div className="py-2 flex items-center justify-between gap-2">
              <span className="text-muted-foreground">Tiền phòng</span>
              <span className="font-semibold text-foreground">{formatVND(preview.roomPrice)}</span>
            </div>

            <div className="py-2 flex items-center justify-between gap-2">
              <span className="text-muted-foreground">
                Tiền điện · {preview.electricityUsageKwh} kWh × {formatVND(preview.electricityUnitPrice)}
              </span>
              <span className="font-semibold text-foreground">
                {formatVND(preview.electricityAmount)}
              </span>
            </div>

            <div className="py-2 flex items-center justify-between gap-2">
              <span className="text-muted-foreground">
                Tiền nước · {preview.occupantsCount} người × {formatVND(preview.waterUnitPricePerPerson)}
              </span>
              <span className="font-semibold text-foreground">
                {formatVND(preview.waterAmount)}
              </span>
            </div>

            <div className="py-2 flex items-center justify-between gap-2">
              <span className="text-muted-foreground">
                Internet · {preview.occupantsCount} người × {formatVND(preview.internetUnitPricePerPerson)}
              </span>
              <span className="font-semibold text-foreground">
                {formatVND(preview.internetAmount)}
              </span>
            </div>

            <div className="py-2 flex items-center justify-between gap-2">
              <span className="text-muted-foreground">Thu gom rác</span>
              <span className="font-semibold text-foreground">
                {formatVND(preview.wasteAmount)}
              </span>
            </div>

            <div className="py-2 flex items-center justify-between gap-2">
              <span className="text-muted-foreground">
                Giữ xe máy · {preview.vehicleCount} xe × {formatVND(preview.parkingUnitPricePerVehicle)}
              </span>
              <span className="font-semibold text-foreground">
                {formatVND(preview.parkingAmount)}
              </span>
            </div>

            <div className="pt-2.5 flex items-center justify-between gap-2 text-sm">
              <span className="font-bold text-foreground">Tổng dự kiến</span>
              <span className="font-bold text-primary">
                {formatVND(preview.totalMonthlyEstimate)}
              </span>
            </div>
          </div>
        </div>
      )}

      {/* Biểu đồ lịch sử tiêu thụ điện 12 tháng */}
      <div className="rounded-xl border border-border bg-card p-4 space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="flex items-center gap-2">
            <BarChart3 className="h-4 w-4 text-primary" />
            <h3 className="text-sm font-bold text-foreground">
              Lịch sử tiêu thụ điện 12 tháng
            </h3>
          </div>
          {history && history.abnormalMonthsCount > 0 && (
            <Badge variant="warning" className="gap-1">
              <AlertTriangle className="h-3 w-3" />
              {history.abnormalMonthsCount} kỳ bất thường
            </Badge>
          )}
        </div>

        {!history || history.items.length === 0 ? (
          <div className="py-8 text-center text-xs text-muted-foreground space-y-1.5">
            <Zap className="h-7 w-7 mx-auto text-muted-foreground/60" />
            <p>Chưa có dữ liệu chỉ số điện cho phòng này.</p>
          </div>
        ) : (
          <>
            <div className="grid grid-cols-3 gap-2.5 text-xs tabular-nums">
              <div className="rounded-lg border border-border bg-muted/30 p-2.5">
                <div className="text-muted-foreground">Trung bình</div>
                <div className="font-bold text-sm text-foreground mt-0.5">
                  {history.averageMonthlyKwh} kWh
                </div>
              </div>
              <div className="rounded-lg border border-border bg-muted/30 p-2.5">
                <div className="text-muted-foreground">Cao nhất</div>
                <div className="font-bold text-sm text-foreground mt-0.5">
                  {history.maxMonthlyKwh} kWh
                </div>
              </div>
              <div className="rounded-lg border border-border bg-muted/30 p-2.5">
                <div className="text-muted-foreground">Tổng tiêu thụ</div>
                <div className="font-bold text-sm text-primary mt-0.5">
                  {history.totalKwh} kWh
                </div>
              </div>
            </div>

            <div className="h-56 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart data={chartData} margin={{ top: 8, right: 8, left: -18, bottom: 0 }}>
                  <CartesianGrid strokeDasharray="3 3" stroke="#E2E8F0" vertical={false} />
                  <XAxis
                    dataKey="monthLabel"
                    tick={{ fontSize: 11, fill: "#64748B" }}
                    axisLine={false}
                    tickLine={false}
                  />
                  <YAxis
                    tick={{ fontSize: 11, fill: "#64748B" }}
                    axisLine={false}
                    tickLine={false}
                  />
                  <Tooltip
                    formatter={(value) => [`${Number(value ?? 0)} kWh`, "Tiêu thụ"]}
                    labelFormatter={(label) => `Kỳ ${label}`}
                    contentStyle={{
                      borderRadius: 10,
                      border: "1px solid #CBD5E1",
                      fontSize: 12,
                    }}
                  />
                  <Bar dataKey="usageKwh" radius={[6, 6, 0, 0]} maxBarSize={36}>
                    {chartData.map((entry) => (
                      <Cell
                        key={entry.billingMonth}
                        fill={entry.isAbnormal ? "#D97706" : "#0F766E"}
                      />
                    ))}
                  </Bar>
                </BarChart>
              </ResponsiveContainer>
            </div>

            {/* Bảng đối chiếu chi tiết */}
            <div className="overflow-x-auto rounded-lg border border-border">
              <table className="w-full text-xs">
                <thead>
                  <tr className="border-b border-border bg-muted/40 text-left font-semibold text-muted-foreground">
                    <th className="px-3 py-2">Kỳ tháng</th>
                    <th className="px-3 py-2">Số cũ → mới</th>
                    <th className="px-3 py-2">Tiêu thụ</th>
                    <th className="px-3 py-2 text-right">Thành tiền</th>
                    <th className="px-3 py-2 text-right">Ảnh</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border tabular-nums">
                  {[...history.items].reverse().map((item) => (
                    <tr key={item.readingId} className="hover:bg-muted/25">
                      <td className="px-3 py-2 font-mono font-medium text-foreground">
                        {item.billingMonth}
                      </td>
                      <td className="px-3 py-2 font-mono text-muted-foreground">
                        {item.oldIndex} → {item.newIndex}
                      </td>
                      <td className="px-3 py-2">
                        <span className="font-semibold text-foreground">{item.usageKwh} kWh</span>
                        {item.isAbnormal && (
                          <Badge variant="warning" className="ml-1.5 text-[10px]">
                            Tăng cao
                          </Badge>
                        )}
                      </td>
                      <td className="px-3 py-2 text-right font-semibold text-foreground">
                        {formatVND(item.amount)}
                      </td>
                      <td className="px-3 py-2 text-right">
                        {item.hasMeterPhoto ? (
                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            disabled={openingPhotoId === item.readingId}
                            onClick={() =>
                              void handleViewMeterPhoto(item.readingId, item.billingMonth)
                            }
                            className="h-7 gap-1 text-[11px]"
                          >
                            {openingPhotoId === item.readingId ? (
                              <Loader2 className="h-3 w-3 animate-spin" />
                            ) : (
                              <Eye className="h-3 w-3" />
                            )}
                            Xem
                          </Button>
                        ) : (
                          <span className="text-muted-foreground">—</span>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}
      </div>

      <FilePreviewModal
        open={modalOpen}
        onOpenChange={setModalOpen}
        files={modalFiles}
        initialIndex={0}
      />
    </div>
  );
}
