"use client";

import * as React from "react";
import axios from "axios";
import { toast } from "sonner";
import {
  Check,
  CheckCircle2,
  Copy,
  Loader2,
  QrCode,
  RefreshCw,
} from "lucide-react";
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
import { formatDateTimeVN, formatVND } from "@/lib/formatters";
import type { ApiResponse, InvoiceQrPayment } from "@/types/api";

interface InvoiceQrPaymentModalProps {
  invoiceId: string | null;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onPaid?: () => void;
}

export function InvoiceQrPaymentModal({
  invoiceId,
  open,
  onOpenChange,
  onPaid,
}: InvoiceQrPaymentModalProps) {
  const [qrData, setQrData] = React.useState<InvoiceQrPayment | null>(null);
  const [loading, setLoading] = React.useState(false);
  const [copiedField, setCopiedField] = React.useState<"account" | "content" | null>(null);
  const notifiedPaidRef = React.useRef(false);

  const loadQr = React.useCallback(
    async (silent = false) => {
      if (!invoiceId) return;
      if (!silent) setLoading(true);
      try {
        const res = await invoicesApi.getQr(invoiceId);
        if (res.success && res.data) {
          setQrData(res.data);
          if (res.data.status === "PAID" && !notifiedPaidRef.current) {
            notifiedPaidRef.current = true;
            if (silent) {
              toast.success(`Hóa đơn ${res.data.invoiceCode} đã được thanh toán thành công.`);
            }
            onPaid?.();
          }
        }
      } catch (error) {
        if (!silent) {
          if (axios.isAxiosError<ApiResponse<null>>(error)) {
            toast.error(error.response?.data?.message || "Không thể tải mã thanh toán VietQR.");
          } else {
            toast.error("Không thể tải mã thanh toán VietQR.");
          }
          onOpenChange(false);
        }
      } finally {
        if (!silent) setLoading(false);
      }
    },
    [invoiceId, onOpenChange, onPaid]
  );

  React.useEffect(() => {
    if (!open || !invoiceId) {
      setQrData(null);
      notifiedPaidRef.current = false;
      return;
    }
    notifiedPaidRef.current = false;
    void loadQr(false);
  }, [open, invoiceId, loadQr]);

  // Tự động kiểm tra trạng thái thanh toán mỗi 6 giây khi hộp thoại đang mở
  React.useEffect(() => {
    if (!open || !invoiceId || !qrData || qrData.status === "PAID") {
      return;
    }
    const timer = window.setInterval(() => {
      void loadQr(true);
    }, 6000);
    return () => window.clearInterval(timer);
  }, [open, invoiceId, qrData, loadQr]);

  const handleCopy = async (text: string, field: "account" | "content") => {
    try {
      await navigator.clipboard.writeText(text);
      setCopiedField(field);
      toast.success(field === "account" ? "Đã sao chép số tài khoản." : "Đã sao chép nội dung chuyển khoản.");
      window.setTimeout(() => {
        setCopiedField((cur) => (cur === field ? null : cur));
      }, 2000);
    } catch {
      toast.error("Không thể sao chép tự động.");
    }
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-md max-h-[92vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <QrCode className="h-5 w-5 text-primary" />
            {qrData ? `Thanh toán ${qrData.invoiceCode}` : "Thanh toán VietQR"}
          </DialogTitle>
          <DialogDescription className="sr-only">
            Quét mã VietQR hoặc chuyển khoản đúng số tiền và nội dung để thanh toán hóa đơn
          </DialogDescription>
        </DialogHeader>

        {loading ? (
          <div className="py-14 flex flex-col items-center justify-center gap-2 text-xs text-muted-foreground">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
            Đang tải mã thanh toán VietQR...
          </div>
        ) : qrData ? (
          <div className="space-y-4 tabular-nums">
            {qrData.status === "PAID" ? (
              <div className="rounded-xl border border-emerald-300 bg-emerald-50/80 dark:border-emerald-800 dark:bg-emerald-950/25 p-5 text-center space-y-2">
                <CheckCircle2 className="h-10 w-10 text-emerald-600 mx-auto" />
                <div className="font-bold text-base text-emerald-800 dark:text-emerald-200">
                  Đã thanh toán thành công
                </div>
                <div className="text-sm font-bold text-foreground">
                  {formatVND(qrData.totalAmount)}
                </div>
                {qrData.paidAt && (
                  <div className="text-xs text-muted-foreground">
                    Ghi nhận lúc {formatDateTimeVN(qrData.paidAt)}
                  </div>
                )}
              </div>
            ) : (
              <>
                <div className="flex flex-col items-center justify-center rounded-xl border border-border bg-white p-4">
                  {/* eslint-disable-next-line @next/next/no-img-element */}
                  <img
                    src={qrData.qrImageUrl}
                    alt={`Mã VietQR ${qrData.invoiceCode}`}
                    className="w-56 h-56 sm:w-64 sm:h-64 object-contain"
                  />
                </div>

                <div className="rounded-xl border border-border bg-muted/25 p-3.5 space-y-2.5 text-xs">
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-muted-foreground">Số tiền</span>
                    <span className="text-base font-bold text-primary">
                      {formatVND(qrData.totalAmount)}
                    </span>
                  </div>

                  <div className="flex items-center justify-between gap-2 pt-2 border-t border-border">
                    <span className="text-muted-foreground">Ngân hàng</span>
                    <span className="font-semibold text-foreground text-right">
                      {qrData.bankName}
                    </span>
                  </div>

                  <div className="flex items-center justify-between gap-2">
                    <span className="text-muted-foreground">Chủ tài khoản</span>
                    <span className="font-semibold text-foreground text-right">
                      {qrData.accountHolder}
                    </span>
                  </div>

                  <div className="flex items-center justify-between gap-2 pt-2 border-t border-border">
                    <div className="min-w-0">
                      <div className="text-muted-foreground">Số tài khoản</div>
                      <div className="font-mono font-bold text-sm text-foreground">
                        {qrData.accountNumber}
                      </div>
                    </div>
                    <Button
                      type="button"
                      size="sm"
                      variant="outline"
                      onClick={() => void handleCopy(qrData.accountNumber, "account")}
                      className="h-8 gap-1 text-xs shrink-0"
                    >
                      {copiedField === "account" ? (
                        <Check className="h-3.5 w-3.5 text-emerald-600" />
                      ) : (
                        <Copy className="h-3.5 w-3.5" />
                      )}
                      Sao chép
                    </Button>
                  </div>

                  <div className="flex items-center justify-between gap-2 pt-2 border-t border-border">
                    <div className="min-w-0">
                      <div className="text-muted-foreground">Nội dung chuyển khoản</div>
                      <div className="font-mono font-bold text-sm text-primary">
                        {qrData.transferContent}
                      </div>
                    </div>
                    <Button
                      type="button"
                      size="sm"
                      variant="outline"
                      onClick={() => void handleCopy(qrData.transferContent, "content")}
                      className="h-8 gap-1 text-xs shrink-0"
                    >
                      {copiedField === "content" ? (
                        <Check className="h-3.5 w-3.5 text-emerald-600" />
                      ) : (
                        <Copy className="h-3.5 w-3.5" />
                      )}
                      Sao chép
                    </Button>
                  </div>
                </div>

                <div className="flex items-center justify-between gap-2">
                  <Badge variant={qrData.status === "OVERDUE" ? "destructive" : "info"}>
                    {qrData.status === "OVERDUE" ? "Quá hạn" : "Chờ thanh toán"}
                  </Badge>
                  <Button
                    type="button"
                    size="sm"
                    variant="outline"
                    onClick={() => void loadQr(false)}
                    className="h-9 gap-1.5 text-xs"
                  >
                    <RefreshCw className="h-3.5 w-3.5" />
                    Kiểm tra trạng thái
                  </Button>
                </div>
              </>
            )}
          </div>
        ) : null}
      </DialogContent>
    </Dialog>
  );
}
