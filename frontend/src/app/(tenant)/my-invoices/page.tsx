"use client";

import * as React from "react";
import axios from "axios";
import { toast } from "sonner";
import {
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Clock,
  Eye,
  Loader2,
  QrCode,
  Receipt,
  RefreshCw,
} from "lucide-react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import { InvoiceQrPaymentModal } from "@/components/invoices/InvoiceQrPaymentModal";
import { InvoicePdfInlinePanel } from "@/components/invoices/InvoicePdfInlinePanel";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { invoicesApi } from "@/lib/api-client";
import { formatDateTimeVN, formatDateVN, formatVND } from "@/lib/formatters";
import type {
  ApiResponse,
  InvoiceDetail,
  InvoiceListResult,
  InvoiceStatusCode,
  PaymentMethodCode,
} from "@/types/api";

function getTenantStatusMeta(status: InvoiceStatusCode): {
  label: string;
  variant: "info" | "success" | "destructive" | "outline";
} {
  switch (status) {
    case "SENT":
      return { label: "Chờ thanh toán", variant: "info" };
    case "PAID":
      return { label: "Đã thanh toán", variant: "success" };
    case "OVERDUE":
      return { label: "Quá hạn", variant: "destructive" };
    default:
      return { label: status, variant: "outline" };
  }
}

function getPaymentMethodLabel(method: PaymentMethodCode | null): string {
  switch (method) {
    case "SEPAY_VIETQR":
      return "Chuyển khoản VietQR";
    case "CASH":
      return "Tiền mặt";
    default:
      return "Chưa thanh toán";
  }
}

function TenantInvoicesContent() {
  const [selectedStatus, setSelectedStatus] = React.useState<InvoiceStatusCode | "">("");
  const [page, setPage] = React.useState(1);
  const [result, setResult] = React.useState<InvoiceListResult | null>(null);
  const [loading, setLoading] = React.useState(true);

  const [detailOpen, setDetailOpen] = React.useState(false);
  const [detailLoading, setDetailLoading] = React.useState(false);
  const [selectedDetail, setSelectedDetail] = React.useState<InvoiceDetail | null>(null);

  const [qrInvoiceId, setQrInvoiceId] = React.useState<string | null>(null);
  const [qrOpen, setQrOpen] = React.useState(false);

  const handleOpenQr = (invoiceId: string) => {
    setQrInvoiceId(invoiceId);
    setQrOpen(true);
  };

  const loadInvoices = React.useCallback(async () => {
    setLoading(true);
    try {
      const res = await invoicesApi.list({
        status: selectedStatus || undefined,
        page,
        pageSize: 12,
      });
      if (res.success && res.data) {
        setResult(res.data);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải danh sách hóa đơn.");
      } else {
        toast.error("Không thể tải danh sách hóa đơn.");
      }
    } finally {
      setLoading(false);
    }
  }, [selectedStatus, page]);

  React.useEffect(() => {
    void loadInvoices();
  }, [loadInvoices]);

  const handleOpenDetail = async (invoiceId: string) => {
    setDetailOpen(true);
    setDetailLoading(true);
    setSelectedDetail(null);
    try {
      const res = await invoicesApi.getById(invoiceId);
      if (res.success && res.data) {
        setSelectedDetail(res.data);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải chi tiết hóa đơn.");
      } else {
        toast.error("Không thể tải chi tiết hóa đơn.");
      }
      setDetailOpen(false);
    } finally {
      setDetailLoading(false);
    }
  };

  const summary = result?.summary;
  const paged = result?.invoices;
  const items = paged?.items ?? [];

  return (
    <AppShell title="Hóa đơn của tôi">
      <div className="space-y-5">
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <h1 className="text-2xl font-bold tracking-tight text-foreground">Hóa đơn của tôi</h1>
          <Button
            type="button"
            variant="outline"
            size="icon"
            aria-label="Làm mới danh sách hóa đơn"
            onClick={() => void loadInvoices()}
            disabled={loading}
            className="h-11 w-11 self-start sm:self-auto"
          >
            <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
          </Button>
        </div>

        {/* KPI Summary */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
          <div className="rounded-xl border border-border bg-card p-3.5 sm:p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-amber-500/10 text-amber-600 shrink-0">
              <Clock className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs text-muted-foreground whitespace-nowrap">Cần thanh toán</div>
              <div className="text-base lg:text-lg font-bold tabular-nums text-amber-600 whitespace-nowrap">
                {formatVND(summary?.totalUnpaidAmount ?? 0)}
              </div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-3.5 sm:p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-emerald-500/10 text-emerald-600 shrink-0">
              <CheckCircle2 className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs text-muted-foreground whitespace-nowrap">Đã thanh toán</div>
              <div className="text-base lg:text-lg font-bold tabular-nums text-emerald-600 whitespace-nowrap">
                {formatVND(summary?.totalPaidAmount ?? 0)}
              </div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-3.5 sm:p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-primary/10 text-primary shrink-0">
              <Receipt className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs text-muted-foreground whitespace-nowrap">Tổng hóa đơn</div>
              <div className="text-base lg:text-lg font-bold tabular-nums whitespace-nowrap">
                {summary?.totalInvoices ?? 0}
              </div>
            </div>
          </div>
        </div>

        {/* Bộ lọc trạng thái */}
        <div className="flex flex-wrap items-center gap-2">
          {(
            [
              { value: "", label: "Tất cả" },
              { value: "SENT", label: "Chờ thanh toán" },
              { value: "OVERDUE", label: "Quá hạn" },
              { value: "PAID", label: "Đã thanh toán" },
            ] as const
          ).map((tab) => (
            <Button
              key={tab.value || "ALL"}
              type="button"
              size="sm"
              variant={selectedStatus === tab.value ? "default" : "outline"}
              onClick={() => {
                setSelectedStatus(tab.value);
                setPage(1);
              }}
              className="min-h-[38px] text-xs"
            >
              {tab.label}
            </Button>
          ))}
        </div>

        {loading ? (
          <div className="rounded-xl border border-border bg-card py-16 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
            Đang tải hóa đơn...
          </div>
        ) : items.length === 0 ? (
          <div className="rounded-xl border border-dashed border-border bg-card py-14 text-center space-y-2 px-4">
            <Receipt className="h-9 w-9 mx-auto text-muted-foreground/70" />
            <p className="text-sm font-semibold text-foreground">Chưa có hóa đơn nào</p>
          </div>
        ) : (
          <>
            {/* Desktop Table */}
            <div className="hidden md:block rounded-xl border border-border bg-card overflow-hidden">
              <div className="overflow-x-auto">
                <table className="w-full text-sm">
                  <thead>
                    <tr className="border-b border-border bg-muted/40 text-left text-xs font-semibold text-muted-foreground">
                      <th className="px-3 py-3 whitespace-nowrap">Mã hóa đơn</th>
                      <th className="px-3 py-3 whitespace-nowrap">Phòng</th>
                      <th className="px-3 py-3 whitespace-nowrap">Hạn thanh toán</th>
                      <th className="px-3 py-3 text-right whitespace-nowrap">Tổng thanh toán</th>
                      <th className="px-3 py-3 whitespace-nowrap">Trạng thái</th>
                      <th className="px-3 py-3 text-right whitespace-nowrap">Thao tác</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border tabular-nums">
                    {items.map((inv) => {
                      const badgeMeta = getTenantStatusMeta(inv.status);
                      return (
                        <tr key={inv.id} className="hover:bg-muted/25 transition-colors">
                          <td className="px-3 py-3 whitespace-nowrap">
                            <div className="font-mono font-bold text-foreground">
                              {inv.invoiceCode}
                            </div>
                            <div className="text-xs text-muted-foreground">Kỳ {inv.billingMonth}</div>
                          </td>
                          <td className="px-3 py-3">
                            <div className="font-semibold text-foreground whitespace-nowrap">
                              Phòng {inv.roomNumber}
                            </div>
                            <div className="text-xs text-muted-foreground truncate max-w-[160px]">
                              {inv.buildingName}
                            </div>
                          </td>
                          <td className="px-3 py-3 text-xs whitespace-nowrap">
                            <div className="font-medium text-foreground">
                              {formatDateVN(inv.dueDate)}
                            </div>
                            {inv.overdueDays > 0 && (
                              <div className="text-rose-600 font-semibold mt-0.5">
                                Trễ {inv.overdueDays} ngày
                              </div>
                            )}
                          </td>
                          <td className="px-3 py-3 text-right font-bold text-foreground whitespace-nowrap">
                            {formatVND(inv.totalAmount)}
                          </td>
                          <td className="px-3 py-3 whitespace-nowrap">
                            <Badge variant={badgeMeta.variant} className="whitespace-nowrap">
                              {badgeMeta.label}
                            </Badge>
                          </td>
                          <td className="px-3 py-3 text-right whitespace-nowrap">
                            <div className="flex items-center justify-end gap-1.5">
                              {(inv.status === "SENT" || inv.status === "OVERDUE") && (
                                <Button
                                  type="button"
                                  size="sm"
                                  onClick={() => handleOpenQr(inv.id)}
                                  className="h-8 gap-1 px-2.5 text-xs whitespace-nowrap shrink-0"
                                >
                                  <QrCode className="h-3.5 w-3.5 shrink-0" />
                                  VietQR
                                </Button>
                              )}
                              <Button
                                type="button"
                                size="sm"
                                variant="outline"
                                onClick={() => void handleOpenDetail(inv.id)}
                                className="h-8 gap-1 px-2.5 text-xs whitespace-nowrap shrink-0"
                              >
                                <Eye className="h-3.5 w-3.5 shrink-0" />
                                Chi tiết
                              </Button>
                            </div>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            </div>

            {/* Mobile Cards */}
            <div className="md:hidden space-y-3">
              {items.map((inv) => {
                const badgeMeta = getTenantStatusMeta(inv.status);
                return (
                  <div
                    key={inv.id}
                    className="rounded-xl border border-border bg-card p-4 space-y-3 tabular-nums"
                  >
                    <div className="flex items-start justify-between gap-2">
                      <div>
                        <div className="font-mono font-bold text-sm text-foreground">
                          {inv.invoiceCode}
                        </div>
                        <div className="text-xs text-muted-foreground mt-0.5">
                          Kỳ {inv.billingMonth} · Phòng {inv.roomNumber}
                        </div>
                      </div>
                      <Badge variant={badgeMeta.variant}>{badgeMeta.label}</Badge>
                    </div>

                    <div className="flex items-center justify-between pt-2 border-t border-border text-xs">
                      <div>
                        <span className="text-muted-foreground">Hạn thanh toán</span>
                        <div className="font-semibold text-foreground mt-0.5">
                          {formatDateVN(inv.dueDate)}
                        </div>
                        {inv.overdueDays > 0 && (
                          <div className="text-rose-600 font-semibold">
                            Trễ {inv.overdueDays} ngày
                          </div>
                        )}
                      </div>
                      <div className="text-right">
                        <span className="text-muted-foreground">Tổng thanh toán</span>
                        <div className="font-bold text-base text-primary mt-0.5">
                          {formatVND(inv.totalAmount)}
                        </div>
                      </div>
                    </div>

                    <div className="flex items-center gap-2">
                      {(inv.status === "SENT" || inv.status === "OVERDUE") && (
                        <Button
                          type="button"
                          onClick={() => handleOpenQr(inv.id)}
                          className="flex-1 min-h-[42px] gap-1.5 text-xs"
                        >
                          <QrCode className="h-4 w-4" />
                          Thanh toán VietQR
                        </Button>
                      )}
                      <Button
                        type="button"
                        variant="outline"
                        onClick={() => void handleOpenDetail(inv.id)}
                        className="flex-1 min-h-[42px] gap-1.5 text-xs"
                      >
                        <Eye className="h-4 w-4" />
                        Chi tiết
                      </Button>
                    </div>
                  </div>
                );
              })}
            </div>

            {paged && paged.totalPages > 1 && (
              <div className="flex items-center justify-between gap-3 pt-1 text-xs text-muted-foreground tabular-nums">
                <span>
                  Trang {paged.pageNumber}/{paged.totalPages} · {paged.totalCount} hóa đơn
                </span>
                <div className="flex items-center gap-1.5">
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={!paged.hasPreviousPage}
                    onClick={() => setPage((p) => Math.max(1, p - 1))}
                    className="h-9 px-3 gap-1"
                  >
                    <ChevronLeft className="h-4 w-4" />
                    Trước
                  </Button>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={!paged.hasNextPage}
                    onClick={() => setPage((p) => p + 1)}
                    className="h-9 px-3 gap-1"
                  >
                    Sau
                    <ChevronRight className="h-4 w-4" />
                  </Button>
                </div>
              </div>
            )}
          </>
        )}
      </div>

      {/* Dialog Chi tiết Hóa đơn */}
      <Dialog open={detailOpen} onOpenChange={setDetailOpen}>
        <DialogContent className="sm:max-w-2xl max-h-[92vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>
              {selectedDetail ? `Hóa đơn ${selectedDetail.invoiceCode}` : "Chi tiết hóa đơn"}
            </DialogTitle>
            <DialogDescription className="sr-only">
              Chi tiết 7 khoản mục tiền phòng và dịch vụ
            </DialogDescription>
          </DialogHeader>

          {detailLoading ? (
            <div className="py-12 flex flex-col items-center justify-center gap-2 text-xs text-muted-foreground">
              <Loader2 className="h-5 w-5 animate-spin text-primary" />
              Đang tải chi tiết hóa đơn...
            </div>
          ) : selectedDetail ? (
            <div className="space-y-4 tabular-nums">
              <div className="rounded-xl border border-border bg-muted/25 p-3.5 grid grid-cols-2 sm:grid-cols-3 gap-3 text-xs">
                <div>
                  <div className="text-muted-foreground">Phòng</div>
                  <div className="font-bold text-foreground mt-0.5">
                    Phòng {selectedDetail.room.roomNumber} · {selectedDetail.room.buildingName}
                  </div>
                </div>
                <div>
                  <div className="text-muted-foreground">Kỳ hóa đơn</div>
                  <div className="font-mono font-semibold text-foreground mt-0.5">
                    {selectedDetail.billingMonth}
                  </div>
                </div>
                <div>
                  <div className="text-muted-foreground">Trạng thái</div>
                  <div className="mt-1 flex flex-wrap items-center gap-1.5">
                    <Badge variant={getTenantStatusMeta(selectedDetail.status).variant}>
                      {getTenantStatusMeta(selectedDetail.status).label}
                    </Badge>
                    {selectedDetail.overdueDays > 0 && (
                      <Badge variant="destructive">Trễ {selectedDetail.overdueDays} ngày</Badge>
                    )}
                  </div>
                </div>
                <div>
                  <div className="text-muted-foreground">Hạn thanh toán</div>
                  <div className="font-semibold text-foreground mt-0.5">
                    {formatDateVN(selectedDetail.dueDate)}
                  </div>
                </div>
                <div className="col-span-2">
                  <div className="text-muted-foreground">Thanh toán</div>
                  <div className="font-semibold text-foreground mt-0.5">
                    {getPaymentMethodLabel(selectedDetail.paymentMethod)}
                    {selectedDetail.paidAt ? ` · ${formatDateTimeVN(selectedDetail.paidAt)}` : ""}
                  </div>
                </div>
              </div>

              <div className="rounded-xl border border-border overflow-hidden">
                <table className="w-full text-xs sm:text-sm">
                  <thead>
                    <tr className="border-b border-border bg-muted/40 text-left text-xs font-semibold text-muted-foreground">
                      <th className="px-3.5 py-2.5">Khoản mục</th>
                      <th className="px-3.5 py-2.5">Chi tiết</th>
                      <th className="px-3.5 py-2.5 text-right">Thành tiền</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    <tr>
                      <td className="px-3.5 py-2.5 font-medium text-foreground">Tiền phòng</td>
                      <td className="px-3.5 py-2.5 text-muted-foreground">1 tháng</td>
                      <td className="px-3.5 py-2.5 text-right font-semibold text-foreground">
                        {formatVND(selectedDetail.lineItems.roomPriceSnapshot)}
                      </td>
                    </tr>
                    <tr>
                      <td className="px-3.5 py-2.5 font-medium text-foreground">Tiền điện</td>
                      <td className="px-3.5 py-2.5 text-muted-foreground">
                        {selectedDetail.lineItems.electricityOldIndex !== null &&
                        selectedDetail.lineItems.electricityNewIndex !== null
                          ? `${selectedDetail.lineItems.electricityOldIndex} → ${selectedDetail.lineItems.electricityNewIndex} · `
                          : ""}
                        {selectedDetail.lineItems.electricityUsageKwh} kWh ×{" "}
                        {formatVND(selectedDetail.lineItems.electricityPriceSnapshot)}
                      </td>
                      <td className="px-3.5 py-2.5 text-right font-semibold text-foreground">
                        {formatVND(selectedDetail.lineItems.electricityAmount)}
                      </td>
                    </tr>
                    <tr>
                      <td className="px-3.5 py-2.5 font-medium text-foreground">Tiền nước</td>
                      <td className="px-3.5 py-2.5 text-muted-foreground">
                        {selectedDetail.lineItems.waterOccupantsCount} người ×{" "}
                        {formatVND(selectedDetail.lineItems.waterPriceSnapshot)}
                      </td>
                      <td className="px-3.5 py-2.5 text-right font-semibold text-foreground">
                        {formatVND(selectedDetail.lineItems.waterAmount)}
                      </td>
                    </tr>
                    <tr>
                      <td className="px-3.5 py-2.5 font-medium text-foreground">Internet</td>
                      <td className="px-3.5 py-2.5 text-muted-foreground">
                        {selectedDetail.lineItems.internetOccupantsCount} người ×{" "}
                        {formatVND(selectedDetail.lineItems.internetPriceSnapshot)}
                      </td>
                      <td className="px-3.5 py-2.5 text-right font-semibold text-foreground">
                        {formatVND(selectedDetail.lineItems.internetAmount)}
                      </td>
                    </tr>
                    <tr>
                      <td className="px-3.5 py-2.5 font-medium text-foreground">Thu gom rác</td>
                      <td className="px-3.5 py-2.5 text-muted-foreground">1 phòng</td>
                      <td className="px-3.5 py-2.5 text-right font-semibold text-foreground">
                        {formatVND(selectedDetail.lineItems.wasteAmount)}
                      </td>
                    </tr>
                    <tr>
                      <td className="px-3.5 py-2.5 font-medium text-foreground">Giữ xe máy</td>
                      <td className="px-3.5 py-2.5 text-muted-foreground">
                        {selectedDetail.lineItems.vehicleCountSnapshot} xe ×{" "}
                        {formatVND(selectedDetail.lineItems.parkingPriceSnapshot)}
                      </td>
                      <td className="px-3.5 py-2.5 text-right font-semibold text-foreground">
                        {formatVND(selectedDetail.lineItems.parkingAmount)}
                      </td>
                    </tr>
                    <tr>
                      <td className="px-3.5 py-2.5 font-medium text-foreground">Phụ thu</td>
                      <td className="px-3.5 py-2.5 text-muted-foreground">
                        {selectedDetail.extraFees.length > 0
                          ? `${selectedDetail.extraFees.length} khoản`
                          : "Không có"}
                      </td>
                      <td className="px-3.5 py-2.5 text-right font-semibold text-foreground">
                        {formatVND(selectedDetail.lineItems.extraFeesAmount)}
                      </td>
                    </tr>
                  </tbody>
                  <tfoot>
                    <tr className="border-t-2 border-border bg-primary/5">
                      <td colSpan={2} className="px-3.5 py-3 font-bold text-foreground">
                        Tổng thanh toán
                      </td>
                      <td className="px-3.5 py-3 text-right text-base font-bold text-primary">
                        {formatVND(selectedDetail.totalAmount)}
                      </td>
                    </tr>
                  </tfoot>
                </table>
              </div>

              {selectedDetail.extraFees.length > 0 && (
                <div className="rounded-xl border border-border p-3.5 space-y-2 text-xs">
                  <div className="font-semibold text-foreground">Chi tiết phụ thu &amp; giảm trừ</div>
                  <div className="divide-y divide-border">
                    {selectedDetail.extraFees.map((fee) => (
                      <div key={fee.id} className="py-1.5 flex items-center justify-between gap-2">
                        <div>
                          <div className="font-medium text-foreground">{fee.feeName}</div>
                          {fee.description && (
                            <div className="text-muted-foreground">{fee.description}</div>
                          )}
                        </div>
                        <span
                          className={`font-semibold ${
                            fee.amount < 0 ? "text-emerald-600" : "text-foreground"
                          }`}
                        >
                          {fee.amount < 0
                            ? `-${formatVND(Math.abs(fee.amount))}`
                            : `+${formatVND(fee.amount)}`}
                        </span>
                      </div>
                    ))}
                  </div>
                </div>
              )}
              {selectedDetail.paymentTransactions?.length > 0 && (
                <div className="rounded-xl border border-border p-3.5 space-y-2 text-xs tabular-nums">
                  <div className="font-semibold text-foreground">Lịch sử giao dịch</div>
                  <div className="divide-y divide-border">
                    {selectedDetail.paymentTransactions.map((tx) => (
                      <div key={tx.id} className="py-2 flex flex-wrap items-center justify-between gap-2">
                        <div className="min-w-0">
                          <div className="font-semibold text-foreground">
                            {getPaymentMethodLabel(tx.paymentMethod)}
                          </div>
                          <div className="text-muted-foreground font-mono break-all">
                            {tx.externalTransactionId} · {formatDateTimeVN(tx.transactionDate)}
                          </div>
                        </div>
                        <span className="font-bold text-emerald-600 shrink-0">
                          {formatVND(tx.amount)}
                        </span>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              <InvoicePdfInlinePanel
                invoiceId={selectedDetail.id}
                invoiceCode={selectedDetail.invoiceCode}
                refreshKey={`${selectedDetail.status}-${selectedDetail.totalAmount}`}
              />

              {(selectedDetail.status === "SENT" || selectedDetail.status === "OVERDUE") && (
                <div className="flex justify-end pt-1">
                  <Button
                    type="button"
                    onClick={() => {
                      setDetailOpen(false);
                      handleOpenQr(selectedDetail.id);
                    }}
                    className="min-h-[42px] gap-1.5"
                  >
                    <QrCode className="h-4 w-4" />
                    Thanh toán VietQR
                  </Button>
                </div>
              )}
            </div>
          ) : null}
        </DialogContent>
      </Dialog>

      <InvoiceQrPaymentModal
        invoiceId={qrInvoiceId}
        open={qrOpen}
        onOpenChange={setQrOpen}
        onPaid={() => void loadInvoices()}
      />
    </AppShell>
  );
}

export default function TenantInvoicesPage() {
  return (
    <RoleGuard allowedRoles={["TENANT"]}>
      <TenantInvoicesContent />
    </RoleGuard>
  );
}
