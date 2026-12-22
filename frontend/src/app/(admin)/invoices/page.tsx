"use client";

import * as React from "react";
import Link from "next/link";
import axios from "axios";
import { toast } from "sonner";
import {
  AlertTriangle,
  Banknote,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Clock,
  Eye,
  FilePlus2,
  FileText,
  Loader2,
  Pencil,
  Plus,
  QrCode,
  Receipt,
  RefreshCw,
  Search,
  Send,
  Trash2,
  Wallet,
  Zap,
} from "lucide-react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import { InvoiceQrPaymentModal } from "@/components/invoices/InvoiceQrPaymentModal";
import { InvoicePdfInlinePanel } from "@/components/invoices/InvoicePdfInlinePanel";
import { OverdueInvoicesBanner } from "@/components/invoices/OverdueInvoicesBanner";
import { useAuth } from "@/providers/AuthProvider";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { buildingsApi, invoicesApi } from "@/lib/api-client";
import { formatDateTimeVN, formatDateVN, formatVND } from "@/lib/formatters";
import type {
  ApiResponse,
  BuildingItem,
  GenerateMonthlyInvoicesResult,
  InvoiceDetail,
  InvoiceExtraFeeItem,
  InvoiceListResult,
  InvoiceStatusCode,
  OverdueInvoiceSummary,
  PaymentMethodCode,
  SendInvoicesBatchResponse,
} from "@/types/api";

function getCurrentMonthLocal(): string {
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, "0");
  return `${y}-${m}`;
}

function getStatusBadgeMeta(status: InvoiceStatusCode): {
  label: string;
  variant: "outline" | "info" | "success" | "destructive" | "secondary";
} {
  switch (status) {
    case "DRAFT":
      return { label: "Nháp", variant: "outline" };
    case "SENT":
      return { label: "Đã gửi", variant: "info" };
    case "PAID":
      return { label: "Đã thanh toán", variant: "success" };
    case "OVERDUE":
      return { label: "Quá hạn", variant: "destructive" };
    case "CANCELLED":
      return { label: "Đã hủy", variant: "secondary" };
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

function InvoicesContent() {
  const { user } = useAuth();
  const isOwner = user?.role === "OWNER";

  const [buildings, setBuildings] = React.useState<BuildingItem[]>([]);
  const [billingMonth, setBillingMonth] = React.useState("");
  const [selectedBuildingId, setSelectedBuildingId] = React.useState("");
  const [selectedStatus, setSelectedStatus] = React.useState<InvoiceStatusCode | "">("");
  const [searchInput, setSearchInput] = React.useState("");
  const [searchKeyword, setSearchKeyword] = React.useState("");
  const [page, setPage] = React.useState(1);

  const [result, setResult] = React.useState<InvoiceListResult | null>(null);
  const [loading, setLoading] = React.useState(true);

  // Dialog Tạo hóa đơn hàng loạt dành cho Chủ nhà
  const [generateDialogOpen, setGenerateDialogOpen] = React.useState(false);
  const [genMonth, setGenMonth] = React.useState("");
  const [genBuildingId, setGenBuildingId] = React.useState("");
  const [genAllowPartial, setGenAllowPartial] = React.useState(false);
  const [generating, setGenerating] = React.useState(false);
  const [genErrorMessage, setGenErrorMessage] = React.useState<string | null>(null);
  const [genResult, setGenResult] = React.useState<GenerateMonthlyInvoicesResult | null>(null);

  // Dialog Chi tiết Hóa đơn 7 khoản mục & Quản lý Phụ thu/Giảm trừ Nháp
  const [detailDialogOpen, setDetailDialogOpen] = React.useState(false);
  const [detailLoading, setDetailLoading] = React.useState(false);
  const [selectedDetail, setSelectedDetail] = React.useState<InvoiceDetail | null>(null);
  const [editingFeeId, setEditingFeeId] = React.useState<string | null>(null);
  const [feeMode, setFeeMode] = React.useState<"CHARGE" | "DISCOUNT">("CHARGE");
  const [feeName, setFeeName] = React.useState("");
  const [feeAmountInput, setFeeAmountInput] = React.useState("");
  const [feeDescription, setFeeDescription] = React.useState("");
  const [submittingFee, setSubmittingFee] = React.useState(false);
  const [deletingFeeId, setDeletingFeeId] = React.useState<string | null>(null);

  // Phát hành hóa đơn đơn lẻ & hàng loạt (DRAFT -> SENT)
  const [sendingInvoiceId, setSendingInvoiceId] = React.useState<string | null>(null);
  const [batchSendDialogOpen, setBatchSendDialogOpen] = React.useState(false);
  const [batchSendMonth, setBatchSendMonth] = React.useState("");
  const [batchSendBuildingId, setBatchSendBuildingId] = React.useState("");
  const [sendingBatch, setSendingBatch] = React.useState(false);
  const [batchSendResult, setBatchSendResult] = React.useState<SendInvoicesBatchResponse | null>(null);

  // Thanh toán VietQR & Xác nhận thu tiền mặt (FR-25)
  const [qrInvoiceId, setQrInvoiceId] = React.useState<string | null>(null);
  const [qrOpen, setQrOpen] = React.useState(false);
  const [cashTarget, setCashTarget] = React.useState<{
    id: string;
    invoiceCode: string;
    roomNumber: string;
    totalAmount: number;
  } | null>(null);
  const [cashNote, setCashNote] = React.useState("");
  const [markingCash, setMarkingCash] = React.useState(false);

  // Danh sách hóa đơn quá hạn cho Banner nhắc nhở trực tiếp & nút quét quá hạn của Chủ nhà
  const [overdueInvoices, setOverdueInvoices] = React.useState<OverdueInvoiceSummary[]>([]);
  const [runningOverdueCheck, setRunningOverdueCheck] = React.useState(false);
  const [initialized, setInitialized] = React.useState(false);

  React.useEffect(() => {
    const curMonth = getCurrentMonthLocal();
    const queryStatus =
      typeof window !== "undefined"
        ? new URLSearchParams(window.location.search).get("status")?.toUpperCase()
        : null;

    if (queryStatus === "OVERDUE") {
      setSelectedStatus("OVERDUE");
      setBillingMonth("");
    } else {
      setBillingMonth(curMonth);
    }
    setGenMonth(curMonth);
    setBatchSendMonth(curMonth);
    setInitialized(true);
  }, []);

  React.useEffect(() => {
    let active = true;
    void buildingsApi
      .list()
      .then((res) => {
        if (!active || !res.success || !res.data) return;
        setBuildings(res.data);
      })
      .catch(() => {
        // Bỏ qua lỗi nạp danh sách dãy phụ
      });
    return () => {
      active = false;
    };
  }, []);

  React.useEffect(() => {
    const timer = window.setTimeout(() => {
      setSearchKeyword(searchInput.trim());
      setPage(1);
    }, 300);
    return () => window.clearTimeout(timer);
  }, [searchInput]);

  const loadOverdueInvoices = React.useCallback(async () => {
    try {
      const res = await invoicesApi.getOverdue(selectedBuildingId || undefined);
      if (res.success && res.data) {
        setOverdueInvoices(res.data);
      }
    } catch {
      // Bỏ qua lỗi phụ khi tải danh sách nhắc công nợ quá hạn
    }
  }, [selectedBuildingId]);

  const loadInvoices = React.useCallback(async () => {
    if (!initialized) return;
    setLoading(true);
    try {
      const res = await invoicesApi.list({
        billingMonth: billingMonth || undefined,
        buildingId: selectedBuildingId || undefined,
        status: selectedStatus || undefined,
        search: searchKeyword || undefined,
        page,
        pageSize: 20,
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
  }, [initialized, billingMonth, selectedBuildingId, selectedStatus, searchKeyword, page]);

  React.useEffect(() => {
    void loadInvoices();
  }, [loadInvoices]);

  React.useEffect(() => {
    if (!initialized) return;
    void loadOverdueInvoices();
  }, [initialized, loadOverdueInvoices]);

  const handleRunOverdueCheck = async () => {
    setRunningOverdueCheck(true);
    try {
      const res = await invoicesApi.runOverdueCheck();
      if (res.success && res.data) {
        const data = res.data;
        if (data.transitionedToOverdueCount > 0 || data.overdue3DayRemindersSentCount > 0) {
          toast.success(
            res.message ||
              `Đã chuyển ${data.transitionedToOverdueCount} hóa đơn sang quá hạn và gửi ${data.overdue3DayRemindersSentCount} nhắc nợ.`
          );
        } else {
          toast.info(res.message || "Không có hóa đơn mới nào cần chuyển quá hạn.");
        }
        await Promise.all([loadInvoices(), loadOverdueInvoices()]);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể quét hóa đơn quá hạn.");
      } else {
        toast.error("Không thể quét hóa đơn quá hạn.");
      }
    } finally {
      setRunningOverdueCheck(false);
    }
  };

  const openGenerateDialog = () => {
    setGenMonth(billingMonth || getCurrentMonthLocal());
    setGenBuildingId(selectedBuildingId);
    setGenAllowPartial(false);
    setGenErrorMessage(null);
    setGenResult(null);
    setGenerateDialogOpen(true);
  };

  const handleGenerateInvoices = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!genMonth) {
      toast.error("Vui lòng chọn kỳ hóa đơn.");
      return;
    }

    setGenerating(true);
    setGenErrorMessage(null);
    setGenResult(null);

    try {
      const res = await invoicesApi.generateMonthly({
        billingMonth: genMonth,
        buildingId: genBuildingId || null,
        allowPartial: genAllowPartial,
      });

      if (res.success && res.data) {
        setGenResult(res.data);
        if (res.data.generatedCount > 0) {
          toast.success(
            res.message || `Đã tạo thành công ${res.data.generatedCount} hóa đơn kỳ ${res.data.billingMonth}.`
          );
        } else {
          toast.info(
            res.message || `Không có hóa đơn mới được tạo cho kỳ ${res.data.billingMonth}.`
          );
        }

        if (genMonth !== billingMonth) {
          setBillingMonth(genMonth);
        } else {
          await loadInvoices();
        }
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        const msg = error.response?.data?.message || "Không thể tạo hóa đơn hàng loạt.";
        setGenErrorMessage(msg);
        toast.error(msg);
      } else {
        setGenErrorMessage("Không thể tạo hóa đơn hàng loạt.");
        toast.error("Không thể tạo hóa đơn hàng loạt.");
      }
    } finally {
      setGenerating(false);
    }
  };

  const resetExtraFeeForm = () => {
    setEditingFeeId(null);
    setFeeMode("CHARGE");
    setFeeName("");
    setFeeAmountInput("");
    setFeeDescription("");
  };

  const handleOpenDetail = async (invoiceId: string) => {
    setDetailDialogOpen(true);
    setDetailLoading(true);
    setSelectedDetail(null);
    resetExtraFeeForm();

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
      setDetailDialogOpen(false);
    } finally {
      setDetailLoading(false);
    }
  };

  const handleStartEditFee = (fee: InvoiceExtraFeeItem) => {
    setEditingFeeId(fee.id);
    setFeeMode(fee.amount < 0 ? "DISCOUNT" : "CHARGE");
    setFeeName(fee.feeName);
    setFeeAmountInput(String(Math.abs(fee.amount)));
    setFeeDescription(fee.description ?? "");
  };

  const handleSubmitExtraFee = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!selectedDetail || selectedDetail.status !== "DRAFT") return;

    const trimmedName = feeName.trim();
    const rawAmount = Number(feeAmountInput);
    if (!trimmedName) {
      toast.error("Vui lòng nhập tên khoản phụ thu hoặc giảm trừ.");
      return;
    }
    if (!Number.isInteger(rawAmount) || rawAmount <= 0) {
      toast.error("Số tiền phải là số nguyên dương hợp lệ.");
      return;
    }

    const signedAmount = feeMode === "DISCOUNT" ? -rawAmount : rawAmount;
    const payload = {
      feeName: trimmedName,
      amount: signedAmount,
      description: feeDescription.trim() || null,
    };

    setSubmittingFee(true);
    try {
      const res = editingFeeId
        ? await invoicesApi.updateExtraFee(selectedDetail.id, editingFeeId, payload)
        : await invoicesApi.addExtraFee(selectedDetail.id, payload);

      if (res.success && res.data) {
        const updated = res.data;
        setSelectedDetail((prev) =>
          prev
            ? {
                ...prev,
                extraFees: updated.extraFees,
                totalAmount: updated.totalAmount,
                lineItems: {
                  ...prev.lineItems,
                  extraFeesAmount: updated.extraFeesAmount,
                },
              }
            : prev
        );
        resetExtraFeeForm();
        toast.success(
          res.message || (editingFeeId ? "Cập nhật khoản phụ thu thành công." : "Thêm khoản phụ thu thành công.")
        );
        void loadInvoices();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể lưu khoản phụ thu.");
      } else {
        toast.error("Không thể lưu khoản phụ thu.");
      }
    } finally {
      setSubmittingFee(false);
    }
  };

  const handleDeleteExtraFee = async (feeId: string) => {
    if (!selectedDetail || selectedDetail.status !== "DRAFT") return;
    setDeletingFeeId(feeId);
    try {
      const res = await invoicesApi.deleteExtraFee(selectedDetail.id, feeId);
      if (res.success && res.data) {
        const updated = res.data;
        setSelectedDetail((prev) =>
          prev
            ? {
                ...prev,
                extraFees: updated.extraFees,
                totalAmount: updated.totalAmount,
                lineItems: {
                  ...prev.lineItems,
                  extraFeesAmount: updated.extraFeesAmount,
                },
              }
            : prev
        );
        if (editingFeeId === feeId) {
          resetExtraFeeForm();
        }
        toast.success(res.message || "Xóa khoản phụ thu thành công.");
        void loadInvoices();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể xóa khoản phụ thu.");
      } else {
        toast.error("Không thể xóa khoản phụ thu.");
      }
    } finally {
      setDeletingFeeId(null);
    }
  };

  const handleSendSingleInvoice = async (invoiceId: string) => {
    setSendingInvoiceId(invoiceId);
    try {
      const res = await invoicesApi.send(invoiceId);
      if (res.success && res.data) {
        if (res.data.emailSent) {
          toast.success(res.message || `Đã phát hành hóa đơn ${res.data.invoiceCode}.`);
        } else {
          toast.warning(res.message || `Đã phát hành hóa đơn ${res.data.invoiceCode}.`);
        }

        setSelectedDetail((prev) =>
          prev && prev.id === invoiceId ? { ...prev, status: res.data!.status } : prev
        );
        resetExtraFeeForm();
        await loadInvoices();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể phát hành hóa đơn.");
      } else {
        toast.error("Không thể phát hành hóa đơn.");
      }
    } finally {
      setSendingInvoiceId(null);
    }
  };

  const openBatchSendDialog = () => {
    setBatchSendMonth(billingMonth || getCurrentMonthLocal());
    setBatchSendBuildingId(selectedBuildingId);
    setBatchSendResult(null);
    setBatchSendDialogOpen(true);
  };

  const handleSendBatchInvoices = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!batchSendMonth) {
      toast.error("Vui lòng chọn kỳ hóa đơn.");
      return;
    }

    setSendingBatch(true);
    setBatchSendResult(null);
    try {
      const res = await invoicesApi.sendBatch({
        billingMonth: batchSendMonth,
        buildingId: batchSendBuildingId || null,
      });
      if (res.success && res.data) {
        setBatchSendResult(res.data);
        if (res.data.sentCount > 0) {
          toast.success(
            res.message || `Đã phát hành ${res.data.sentCount} hóa đơn kỳ ${res.data.billingMonth}.`
          );
          await loadInvoices();
        } else {
          toast.info(res.message || "Không có hóa đơn nháp nào cần phát hành.");
        }
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể phát hành hóa đơn hàng loạt.");
      } else {
        toast.error("Không thể phát hành hóa đơn hàng loạt.");
      }
    } finally {
      setSendingBatch(false);
    }
  };

  const openQrModal = (invoiceId: string) => {
    setQrInvoiceId(invoiceId);
    setQrOpen(true);
  };

  const openCashDialog = (target: {
    id: string;
    invoiceCode: string;
    roomNumber: string;
    totalAmount: number;
  }) => {
    setCashTarget(target);
    setCashNote("");
  };

  const handleConfirmCashPayment = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!cashTarget) return;

    setMarkingCash(true);
    try {
      const res = await invoicesApi.markCashPaid(cashTarget.id, {
        note: cashNote.trim() || null,
      });
      if (res.success && res.data) {
        const paidData = res.data;
        toast.success(res.message || `Đã xác nhận thu tiền mặt hóa đơn ${paidData.invoiceCode}.`);
        setSelectedDetail((prev) =>
          prev && prev.id === paidData.invoiceId
            ? {
                ...prev,
                status: paidData.status,
                paymentMethod: paidData.paymentMethod,
                paidAt: paidData.paidAt,
                overdueDays: 0,
              }
            : prev
        );
        setCashTarget(null);
        setCashNote("");
        await Promise.all([loadInvoices(), loadOverdueInvoices()]);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể xác nhận thu tiền mặt.");
      } else {
        toast.error("Không thể xác nhận thu tiền mặt.");
      }
    } finally {
      setMarkingCash(false);
    }
  };

  const summary = result?.summary;
  const paged = result?.invoices;
  const items = paged?.items ?? [];

  return (
    <AppShell title="Hóa đơn">
      <div className="space-y-5">
        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <h1 className="text-2xl font-bold tracking-tight text-foreground">Hóa đơn</h1>
          <div className="flex flex-wrap items-center gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={openBatchSendDialog}
              className="min-h-[44px] gap-1.5"
            >
              <Send className="h-4 w-4" />
              Phát hành cả kỳ
            </Button>
            {isOwner && (
              <Button
                type="button"
                variant="outline"
                onClick={() => void handleRunOverdueCheck()}
                disabled={runningOverdueCheck}
                className="min-h-[44px] gap-1.5"
              >
                {runningOverdueCheck ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <AlertTriangle className="h-4 w-4" />
                )}
                Quét quá hạn
              </Button>
            )}
            {isOwner && (
              <Button
                type="button"
                onClick={openGenerateDialog}
                className="min-h-[44px] gap-1.5"
              >
                <FilePlus2 className="h-4 w-4" />
                Tạo hóa đơn tháng
              </Button>
            )}
            <Button
              type="button"
              variant="outline"
              size="icon"
              aria-label="Làm mới danh sách hóa đơn"
              onClick={() => void Promise.all([loadInvoices(), loadOverdueInvoices()])}
              disabled={loading}
              className="h-11 w-11"
            >
              <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
            </Button>
          </div>
        </div>

        <OverdueInvoicesBanner
          items={overdueInvoices}
          onFilterOverdue={() => {
            setBillingMonth("");
            setSelectedStatus("OVERDUE");
            setPage(1);
          }}
          onSelectInvoice={(invoiceId) => void handleOpenDetail(invoiceId)}
        />

        {/* KPI Strip */}
        <div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-primary/10 text-primary shrink-0">
              <Receipt className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs text-muted-foreground">Tổng hóa đơn</div>
              <div className="text-xl font-bold tabular-nums">{summary?.totalInvoices ?? 0}</div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-slate-500/10 text-slate-600 shrink-0">
              <FileText className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs text-muted-foreground">Chờ phát hành</div>
              <div className="text-xl font-bold tabular-nums">{summary?.draftCount ?? 0}</div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-amber-500/10 text-amber-600 shrink-0">
              <Clock className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs text-muted-foreground">Chưa thanh toán</div>
              <div className="text-lg font-bold tabular-nums truncate">
                {formatVND(summary?.totalUnpaidAmount ?? 0)}
              </div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-emerald-500/10 text-emerald-600 shrink-0">
              <Wallet className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs text-muted-foreground">Đã thu</div>
              <div className="text-lg font-bold tabular-nums text-emerald-600 truncate">
                {formatVND(summary?.totalPaidAmount ?? 0)}
              </div>
            </div>
          </div>
        </div>

        {/* Bộ lọc */}
        <div className="rounded-xl border border-border bg-card p-3.5">
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
            <div className="space-y-1">
              <label htmlFor="inv-month" className="text-xs font-medium text-muted-foreground">
                Kỳ hóa đơn
              </label>
              <Input
                id="inv-month"
                type="month"
                value={billingMonth}
                onChange={(e) => {
                  setBillingMonth(e.target.value);
                  setPage(1);
                }}
                className="h-10 text-sm tabular-nums"
              />
            </div>

            <div className="space-y-1">
              <label htmlFor="inv-building" className="text-xs font-medium text-muted-foreground">
                Dãy trọ
              </label>
              <select
                id="inv-building"
                value={selectedBuildingId}
                onChange={(e) => {
                  setSelectedBuildingId(e.target.value);
                  setPage(1);
                }}
                className="w-full h-10 rounded-lg border border-input bg-background px-3 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
              >
                <option value="">Tất cả dãy trọ</option>
                {buildings.map((b) => (
                  <option key={b.id} value={b.id}>
                    {b.name}
                  </option>
                ))}
              </select>
            </div>

            <div className="space-y-1">
              <label htmlFor="inv-status" className="text-xs font-medium text-muted-foreground">
                Trạng thái
              </label>
              <select
                id="inv-status"
                value={selectedStatus}
                onChange={(e) => {
                  setSelectedStatus(e.target.value as InvoiceStatusCode | "");
                  setPage(1);
                }}
                className="w-full h-10 rounded-lg border border-input bg-background px-3 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
              >
                <option value="">Tất cả trạng thái</option>
                <option value="DRAFT">Nháp</option>
                <option value="SENT">Đã gửi</option>
                <option value="PAID">Đã thanh toán</option>
                <option value="OVERDUE">Quá hạn</option>
                <option value="CANCELLED">Đã hủy</option>
              </select>
            </div>

            <div className="space-y-1">
              <label htmlFor="inv-search" className="text-xs font-medium text-muted-foreground">
                Tìm kiếm
              </label>
              <div className="relative">
                <Search className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                <Input
                  id="inv-search"
                  value={searchInput}
                  onChange={(e) => setSearchInput(e.target.value)}
                  placeholder="Mã hóa đơn, phòng, khách..."
                  className="pl-9 h-10 text-sm"
                />
              </div>
            </div>
          </div>
        </div>

        {/* Danh sách Hóa đơn */}
        {loading ? (
          <div className="rounded-xl border border-border bg-card py-16 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
            Đang tải danh sách hóa đơn...
          </div>
        ) : items.length === 0 ? (
          <div className="rounded-xl border border-dashed border-border bg-card py-14 text-center space-y-3 px-4">
            <Receipt className="h-9 w-9 mx-auto text-muted-foreground/70" />
            <p className="text-sm font-semibold text-foreground">Chưa có hóa đơn cho bộ lọc này</p>
            {isOwner && (
              <Button type="button" onClick={openGenerateDialog} className="min-h-[42px] gap-1.5">
                <FilePlus2 className="h-4 w-4" />
                Tạo hóa đơn tháng
              </Button>
            )}
          </div>
        ) : (
          <>
            {/* Desktop Table */}
            <div className="hidden md:block rounded-xl border border-border bg-card overflow-hidden">
              <div className="overflow-x-auto">
                <table className="w-full text-sm">
                  <thead>
                    <tr className="border-b border-border bg-muted/40 text-left text-xs font-semibold text-muted-foreground">
                      <th className="px-4 py-3">Mã hóa đơn</th>
                      <th className="px-4 py-3">Phòng &amp; Khách thuê</th>
                      <th className="px-4 py-3">Hạn thanh toán</th>
                      <th className="px-4 py-3 text-right">Tiền phòng</th>
                      <th className="px-4 py-3 text-right">Dịch vụ</th>
                      <th className="px-4 py-3 text-right">Tổng tiền</th>
                      <th className="px-4 py-3">Trạng thái</th>
                      <th className="px-4 py-3 text-right">Thao tác</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border tabular-nums">
                    {items.map((inv) => {
                      const badgeMeta = getStatusBadgeMeta(inv.status);
                      return (
                        <tr key={inv.id} className="hover:bg-muted/25 transition-colors">
                          <td className="px-4 py-3">
                            <div className="font-mono font-bold text-foreground">
                              {inv.invoiceCode}
                            </div>
                            <div className="text-xs text-muted-foreground">{inv.billingMonth}</div>
                          </td>
                          <td className="px-4 py-3">
                            <div className="font-semibold text-foreground">
                              Phòng {inv.roomNumber} · {inv.buildingName}
                            </div>
                            <div className="text-xs text-muted-foreground">
                              {inv.representativeTenantName} · {inv.representativeTenantPhone}
                            </div>
                          </td>
                          <td className="px-4 py-3 text-xs">
                            <div className="font-medium text-foreground">
                              {formatDateVN(inv.dueDate)}
                            </div>
                            {inv.overdueDays > 0 && (
                              <div className="text-rose-600 font-semibold mt-0.5">
                                Trễ {inv.overdueDays} ngày
                              </div>
                            )}
                          </td>
                          <td className="px-4 py-3 text-right text-muted-foreground">
                            {formatVND(inv.roomPriceSnapshot)}
                          </td>
                          <td className="px-4 py-3 text-right text-muted-foreground">
                            {formatVND(inv.totalUtilitiesAmount + inv.extraFeesAmount)}
                          </td>
                          <td className="px-4 py-3 text-right font-bold text-foreground">
                            {formatVND(inv.totalAmount)}
                          </td>
                          <td className="px-4 py-3">
                            <Badge variant={badgeMeta.variant}>{badgeMeta.label}</Badge>
                          </td>
                          <td className="px-4 py-3 text-right">
                            <div className="flex items-center justify-end gap-1.5">
                              {inv.status === "DRAFT" && (
                                <Button
                                  type="button"
                                  size="sm"
                                  disabled={sendingInvoiceId === inv.id}
                                  onClick={() => void handleSendSingleInvoice(inv.id)}
                                  className="h-8 gap-1 text-xs"
                                >
                                  {sendingInvoiceId === inv.id ? (
                                    <Loader2 className="h-3.5 w-3.5 animate-spin" />
                                  ) : (
                                    <Send className="h-3.5 w-3.5" />
                                  )}
                                  Phát hành
                                </Button>
                              )}
                              {(inv.status === "SENT" || inv.status === "OVERDUE") && (
                                <>
                                  <Button
                                    type="button"
                                    size="sm"
                                    variant="outline"
                                    onClick={() => openQrModal(inv.id)}
                                    className="h-8 gap-1 text-xs"
                                  >
                                    <QrCode className="h-3.5 w-3.5" />
                                    Mã QR
                                  </Button>
                                  <Button
                                    type="button"
                                    size="sm"
                                    onClick={() =>
                                      openCashDialog({
                                        id: inv.id,
                                        invoiceCode: inv.invoiceCode,
                                        roomNumber: inv.roomNumber,
                                        totalAmount: inv.totalAmount,
                                      })
                                    }
                                    className="h-8 gap-1 text-xs"
                                  >
                                    <Banknote className="h-3.5 w-3.5" />
                                    Thu tiền mặt
                                  </Button>
                                </>
                              )}
                              <Button
                                type="button"
                                size="sm"
                                variant="outline"
                                onClick={() => void handleOpenDetail(inv.id)}
                                className="h-8 gap-1 text-xs"
                              >
                                <Eye className="h-3.5 w-3.5" />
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
                const badgeMeta = getStatusBadgeMeta(inv.status);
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
                        <div className="text-xs font-semibold text-foreground mt-0.5">
                          Phòng {inv.roomNumber} · {inv.buildingName}
                        </div>
                        <div className="text-xs text-muted-foreground">
                          {inv.representativeTenantName}
                        </div>
                      </div>
                      <Badge variant={badgeMeta.variant}>{badgeMeta.label}</Badge>
                    </div>

                    <div className="grid grid-cols-2 gap-2 pt-2 border-t border-border text-xs">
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

                    <div className="flex flex-wrap items-center gap-2">
                      {inv.status === "DRAFT" && (
                        <Button
                          type="button"
                          disabled={sendingInvoiceId === inv.id}
                          onClick={() => void handleSendSingleInvoice(inv.id)}
                          className="flex-1 min-h-[42px] gap-1.5 text-xs"
                        >
                          {sendingInvoiceId === inv.id ? (
                            <Loader2 className="h-4 w-4 animate-spin" />
                          ) : (
                            <Send className="h-4 w-4" />
                          )}
                          Phát hành
                        </Button>
                      )}
                      {(inv.status === "SENT" || inv.status === "OVERDUE") && (
                        <>
                          <Button
                            type="button"
                            variant="outline"
                            onClick={() => openQrModal(inv.id)}
                            className="min-h-[42px] gap-1.5 text-xs"
                          >
                            <QrCode className="h-4 w-4" />
                            Mã QR
                          </Button>
                          <Button
                            type="button"
                            onClick={() =>
                              openCashDialog({
                                id: inv.id,
                                invoiceCode: inv.invoiceCode,
                                roomNumber: inv.roomNumber,
                                totalAmount: inv.totalAmount,
                              })
                            }
                            className="flex-1 min-h-[42px] gap-1.5 text-xs"
                          >
                            <Banknote className="h-4 w-4" />
                            Thu tiền mặt
                          </Button>
                        </>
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

            {/* Pagination */}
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

      {/* Dialog Tạo hóa đơn hàng loạt dành cho Chủ nhà */}
      <Dialog open={generateDialogOpen} onOpenChange={setGenerateDialogOpen}>
        <DialogContent className="sm:max-w-lg max-h-[92vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>Tạo hóa đơn tháng</DialogTitle>
            <DialogDescription className="sr-only">
              Sinh hóa đơn hàng loạt theo kỳ tháng và dãy trọ
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleGenerateInvoices} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
              <div className="space-y-1.5">
                <label htmlFor="gen-month" className="text-sm font-medium text-foreground">
                  Kỳ hóa đơn *
                </label>
                <Input
                  id="gen-month"
                  type="month"
                  required
                  value={genMonth}
                  onChange={(e) => setGenMonth(e.target.value)}
                  className="tabular-nums"
                />
              </div>

              <div className="space-y-1.5">
                <label htmlFor="gen-building" className="text-sm font-medium text-foreground">
                  Phạm vi dãy trọ
                </label>
                <select
                  id="gen-building"
                  value={genBuildingId}
                  onChange={(e) => setGenBuildingId(e.target.value)}
                  className="w-full h-10 rounded-lg border border-input bg-background px-3 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                >
                  <option value="">Tất cả dãy trọ</option>
                  {buildings.map((b) => (
                    <option key={b.id} value={b.id}>
                      {b.name}
                    </option>
                  ))}
                </select>
              </div>
            </div>

            <label className="inline-flex items-center gap-2 text-xs font-medium text-foreground cursor-pointer select-none">
              <input
                type="checkbox"
                checked={genAllowPartial}
                onChange={(e) => setGenAllowPartial(e.target.checked)}
                className="h-4 w-4 rounded border-input accent-primary"
              />
              <span>Tạo trước các phòng đã đủ chỉ số điện</span>
            </label>

            {genErrorMessage && (
              <div className="rounded-xl border border-amber-300 bg-amber-50/80 dark:border-amber-800 dark:bg-amber-950/25 p-3.5 space-y-2.5 text-xs">
                <div className="flex items-start gap-2 text-amber-800 dark:text-amber-200 font-medium">
                  <AlertTriangle className="h-4 w-4 shrink-0 mt-0.5 text-amber-600" />
                  <span>{genErrorMessage}</span>
                </div>
                <Button asChild type="button" size="sm" variant="outline" className="h-8 gap-1.5">
                  <Link href="/electricity">
                    <Zap className="h-3.5 w-3.5" />
                    Đi tới Ghi chỉ số điện
                  </Link>
                </Button>
              </div>
            )}

            {genResult && (
              <div className="rounded-xl border border-emerald-300 bg-emerald-50/70 dark:border-emerald-800 dark:bg-emerald-950/20 p-3.5 space-y-2 text-xs tabular-nums">
                <div className="flex items-center gap-2 font-semibold text-emerald-800 dark:text-emerald-200">
                  <CheckCircle2 className="h-4 w-4 text-emerald-600 shrink-0" />
                  <span>Hoàn tất tạo hóa đơn kỳ {genResult.billingMonth}</span>
                </div>
                <div className="grid grid-cols-3 gap-2 pt-1">
                  <div className="rounded-lg bg-background border border-border p-2">
                    <div className="text-muted-foreground">Đã tạo mới</div>
                    <div className="text-base font-bold text-primary">
                      {genResult.generatedCount}
                    </div>
                  </div>
                  <div className="rounded-lg bg-background border border-border p-2">
                    <div className="text-muted-foreground">Đã có sẵn</div>
                    <div className="text-base font-bold text-foreground">
                      {genResult.skippedExistingCount}
                    </div>
                  </div>
                  <div className="rounded-lg bg-background border border-border p-2">
                    <div className="text-muted-foreground">Thiếu số điện</div>
                    <div className="text-base font-bold text-amber-600">
                      {genResult.missingElectricityReadingRooms.length}
                    </div>
                  </div>
                </div>
                {genResult.missingElectricityReadingRooms.length > 0 && (
                  <div className="pt-1 text-amber-700 dark:text-amber-300">
                    Chưa chốt số điện:{" "}
                    <strong>
                      {genResult.missingElectricityReadingRooms
                        .map((r) => r.roomNumber)
                        .join(", ")}
                    </strong>
                  </div>
                )}
              </div>
            )}

            <DialogFooter className="gap-2 pt-1">
              <Button
                type="button"
                variant="outline"
                onClick={() => setGenerateDialogOpen(false)}
                className="min-h-[42px]"
              >
                Đóng
              </Button>
              <Button type="submit" disabled={generating} className="min-h-[42px] gap-1.5">
                {generating ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <FilePlus2 className="h-4 w-4" />
                )}
                Tạo hóa đơn
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* Dialog Chi tiết Hóa đơn 7 khoản mục */}
      <Dialog open={detailDialogOpen} onOpenChange={setDetailDialogOpen}>
        <DialogContent className="sm:max-w-2xl max-h-[92vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>
              {selectedDetail ? `Hóa đơn ${selectedDetail.invoiceCode}` : "Chi tiết hóa đơn"}
            </DialogTitle>
            <DialogDescription className="sr-only">
              Chi tiết các khoản tiền phòng, điện, nước, Internet, rác, giữ xe và phụ thu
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
                  <div className="text-muted-foreground">Khách đại diện</div>
                  <div className="font-semibold text-foreground mt-0.5">
                    {selectedDetail.representativeTenant.fullName}
                  </div>
                  <div className="text-muted-foreground">
                    {selectedDetail.representativeTenant.phoneNumber}
                  </div>
                </div>
                <div>
                  <div className="text-muted-foreground">Trạng thái</div>
                  <div className="mt-1 flex flex-wrap items-center gap-1.5">
                    <Badge variant={getStatusBadgeMeta(selectedDetail.status).variant}>
                      {getStatusBadgeMeta(selectedDetail.status).label}
                    </Badge>
                    {selectedDetail.overdueDays > 0 && (
                      <Badge variant="destructive">Trễ {selectedDetail.overdueDays} ngày</Badge>
                    )}
                  </div>
                </div>
                <div>
                  <div className="text-muted-foreground">Kỳ hóa đơn</div>
                  <div className="font-mono font-semibold text-foreground mt-0.5">
                    {selectedDetail.billingMonth}
                  </div>
                </div>
                <div>
                  <div className="text-muted-foreground">Hạn thanh toán</div>
                  <div className="font-semibold text-foreground mt-0.5">
                    {formatDateVN(selectedDetail.dueDate)}
                  </div>
                </div>
                <div>
                  <div className="text-muted-foreground">Thanh toán</div>
                  <div className="font-semibold text-foreground mt-0.5">
                    {getPaymentMethodLabel(selectedDetail.paymentMethod)}
                  </div>
                  {selectedDetail.paidAt && (
                    <div className="text-muted-foreground">
                      {formatDateTimeVN(selectedDetail.paidAt)}
                    </div>
                  )}
                </div>
              </div>

              {/* Bảng 7 khoản mục bất biến */}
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

              {selectedDetail.status === "DRAFT" ? (
                <div className="rounded-xl border border-border bg-muted/20 p-3.5 space-y-3.5 text-xs">
                  <div className="font-semibold text-sm text-foreground">
                    Phụ thu &amp; Giảm trừ
                  </div>

                  {selectedDetail.extraFees.length > 0 && (
                    <div className="divide-y divide-border rounded-lg border border-border bg-card px-3">
                      {selectedDetail.extraFees.map((fee) => (
                        <div
                          key={fee.id}
                          className="py-2.5 flex flex-wrap items-center justify-between gap-2"
                        >
                          <div className="min-w-0 flex-1">
                            <div className="font-semibold text-foreground">{fee.feeName}</div>
                            {fee.description && (
                              <div className="text-muted-foreground mt-0.5">{fee.description}</div>
                            )}
                          </div>
                          <div className="flex items-center gap-2 shrink-0">
                            <span
                              className={`font-bold tabular-nums ${
                                fee.amount < 0 ? "text-emerald-600" : "text-foreground"
                              }`}
                            >
                              {fee.amount < 0
                                ? `-${formatVND(Math.abs(fee.amount))}`
                                : `+${formatVND(fee.amount)}`}
                            </span>
                            <Button
                              type="button"
                              size="icon"
                              variant="outline"
                              aria-label={`Sửa khoản ${fee.feeName}`}
                              onClick={() => handleStartEditFee(fee)}
                              className="h-8 w-8"
                            >
                              <Pencil className="h-3.5 w-3.5" />
                            </Button>
                            <Button
                              type="button"
                              size="icon"
                              variant="outline"
                              aria-label={`Xóa khoản ${fee.feeName}`}
                              disabled={deletingFeeId === fee.id}
                              onClick={() => void handleDeleteExtraFee(fee.id)}
                              className="h-8 w-8 text-rose-600 hover:text-rose-700"
                            >
                              {deletingFeeId === fee.id ? (
                                <Loader2 className="h-3.5 w-3.5 animate-spin" />
                              ) : (
                                <Trash2 className="h-3.5 w-3.5" />
                              )}
                            </Button>
                          </div>
                        </div>
                      ))}
                    </div>
                  )}

                  <form
                    onSubmit={handleSubmitExtraFee}
                    className="rounded-lg border border-border bg-card p-3 space-y-3"
                  >
                    <div className="flex items-center gap-2">
                      <Button
                        type="button"
                        size="sm"
                        variant={feeMode === "CHARGE" ? "default" : "outline"}
                        onClick={() => setFeeMode("CHARGE")}
                        className="h-8 text-xs flex-1"
                      >
                        Phụ thu
                      </Button>
                      <Button
                        type="button"
                        size="sm"
                        variant={feeMode === "DISCOUNT" ? "default" : "outline"}
                        onClick={() => setFeeMode("DISCOUNT")}
                        className="h-8 text-xs flex-1"
                      >
                        Giảm trừ
                      </Button>
                    </div>

                    <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
                      <div className="space-y-1">
                        <label htmlFor="fee-name" className="font-medium text-foreground">
                          Tên khoản *
                        </label>
                        <Input
                          id="fee-name"
                          required
                          maxLength={150}
                          value={feeName}
                          onChange={(e) => setFeeName(e.target.value)}
                          placeholder="Làm thêm thẻ từ, sửa khóa..."
                          className="h-9 text-xs"
                        />
                      </div>
                      <div className="space-y-1">
                        <label htmlFor="fee-amount" className="font-medium text-foreground">
                          Số tiền · VNĐ *
                        </label>
                        <Input
                          id="fee-amount"
                          type="number"
                          min={1}
                          step={1000}
                          required
                          value={feeAmountInput}
                          onChange={(e) => setFeeAmountInput(e.target.value)}
                          placeholder="50000"
                          className="h-9 text-xs font-mono tabular-nums"
                        />
                      </div>
                    </div>

                    <div className="space-y-1">
                      <label htmlFor="fee-desc" className="font-medium text-foreground">
                        Ghi chú
                      </label>
                      <Input
                        id="fee-desc"
                        maxLength={500}
                        value={feeDescription}
                        onChange={(e) => setFeeDescription(e.target.value)}
                        placeholder="Nhập lý do hoặc ngày phát sinh..."
                        className="h-9 text-xs"
                      />
                    </div>

                    <div className="flex items-center justify-end gap-2">
                      {editingFeeId && (
                        <Button
                          type="button"
                          size="sm"
                          variant="outline"
                          onClick={resetExtraFeeForm}
                          className="h-9 text-xs"
                        >
                          Hủy sửa
                        </Button>
                      )}
                      <Button
                        type="submit"
                        size="sm"
                        disabled={submittingFee}
                        className="h-9 gap-1.5 text-xs"
                      >
                        {submittingFee ? (
                          <Loader2 className="h-3.5 w-3.5 animate-spin" />
                        ) : (
                          <Plus className="h-3.5 w-3.5" />
                        )}
                        {editingFeeId ? "Lưu thay đổi" : "Thêm khoản"}
                      </Button>
                    </div>
                  </form>

                  <div className="pt-1 flex justify-end">
                    <Button
                      type="button"
                      disabled={sendingInvoiceId === selectedDetail.id}
                      onClick={() => void handleSendSingleInvoice(selectedDetail.id)}
                      className="min-h-[42px] gap-1.5"
                    >
                      {sendingInvoiceId === selectedDetail.id ? (
                        <Loader2 className="h-4 w-4 animate-spin" />
                      ) : (
                        <Send className="h-4 w-4" />
                      )}
                      Phát hành hóa đơn này
                    </Button>
                  </div>
                </div>
              ) : (
                selectedDetail.extraFees.length > 0 && (
                  <div className="rounded-xl border border-border p-3.5 space-y-2 text-xs">
                    <div className="font-semibold text-foreground">Danh sách khoản phụ thu</div>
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
                )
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
                refreshKey={`${selectedDetail.status}-${selectedDetail.totalAmount}-${selectedDetail.extraFees.length}`}
              />

              {(selectedDetail.status === "SENT" || selectedDetail.status === "OVERDUE") && (
                <div className="flex flex-wrap items-center justify-end gap-2 pt-1">
                  <Button
                    type="button"
                    variant="outline"
                    onClick={() => openQrModal(selectedDetail.id)}
                    className="min-h-[42px] gap-1.5"
                  >
                    <QrCode className="h-4 w-4" />
                    Mã VietQR
                  </Button>
                  <Button
                    type="button"
                    onClick={() =>
                      openCashDialog({
                        id: selectedDetail.id,
                        invoiceCode: selectedDetail.invoiceCode,
                        roomNumber: selectedDetail.room.roomNumber,
                        totalAmount: selectedDetail.totalAmount,
                      })
                    }
                    className="min-h-[42px] gap-1.5"
                  >
                    <Banknote className="h-4 w-4" />
                    Xác nhận thu tiền mặt
                  </Button>
                </div>
              )}
            </div>
          ) : null}
        </DialogContent>
      </Dialog>

      {/* Dialog Xác nhận thu tiền mặt */}
      <Dialog open={Boolean(cashTarget)} onOpenChange={(open) => !open && setCashTarget(null)}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>Xác nhận thu tiền mặt</DialogTitle>
            <DialogDescription className="sr-only">
              Đánh dấu hóa đơn đã thanh toán bằng tiền mặt và gửi biên lai
            </DialogDescription>
          </DialogHeader>

          {cashTarget && (
            <form onSubmit={handleConfirmCashPayment} className="space-y-4">
              <div className="rounded-xl border border-border bg-muted/25 p-3.5 space-y-1.5 text-xs tabular-nums">
                <div className="flex justify-between gap-2">
                  <span className="text-muted-foreground">Mã hóa đơn</span>
                  <span className="font-mono font-bold text-foreground">
                    {cashTarget.invoiceCode}
                  </span>
                </div>
                <div className="flex justify-between gap-2">
                  <span className="text-muted-foreground">Phòng</span>
                  <span className="font-semibold text-foreground">
                    Phòng {cashTarget.roomNumber}
                  </span>
                </div>
                <div className="flex justify-between gap-2 pt-1.5 border-t border-border">
                  <span className="font-semibold text-foreground">Số tiền thu</span>
                  <span className="text-base font-bold text-primary">
                    {formatVND(cashTarget.totalAmount)}
                  </span>
                </div>
              </div>

              <div className="space-y-1.5">
                <label htmlFor="cash-note" className="text-sm font-medium text-foreground">
                  Ghi chú thu tiền
                </label>
                <Input
                  id="cash-note"
                  maxLength={500}
                  value={cashNote}
                  onChange={(e) => setCashNote(e.target.value)}
                  placeholder="Thu tiền mặt trực tiếp tại phòng..."
                />
              </div>

              <DialogFooter className="gap-2 pt-1">
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setCashTarget(null)}
                  className="min-h-[42px]"
                >
                  Hủy
                </Button>
                <Button type="submit" disabled={markingCash} className="min-h-[42px] gap-1.5">
                  {markingCash ? (
                    <Loader2 className="h-4 w-4 animate-spin" />
                  ) : (
                    <Banknote className="h-4 w-4" />
                  )}
                  Xác nhận đã thu
                </Button>
              </DialogFooter>
            </form>
          )}
        </DialogContent>
      </Dialog>

      <InvoiceQrPaymentModal
        invoiceId={qrInvoiceId}
        open={qrOpen}
        onOpenChange={setQrOpen}
        onPaid={() => void loadInvoices()}
      />

      {/* Dialog Phát hành Hóa đơn Hàng loạt */}
      <Dialog open={batchSendDialogOpen} onOpenChange={setBatchSendDialogOpen}>
        <DialogContent className="sm:max-w-lg max-h-[92vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>Phát hành hóa đơn cả kỳ</DialogTitle>
            <DialogDescription className="sr-only">
              Gửi toàn bộ hóa đơn nháp theo kỳ tháng và dãy trọ qua email và thông báo
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleSendBatchInvoices} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
              <div className="space-y-1.5">
                <label htmlFor="send-month" className="text-sm font-medium text-foreground">
                  Kỳ hóa đơn *
                </label>
                <Input
                  id="send-month"
                  type="month"
                  required
                  value={batchSendMonth}
                  onChange={(e) => setBatchSendMonth(e.target.value)}
                  className="tabular-nums"
                />
              </div>

              <div className="space-y-1.5">
                <label htmlFor="send-building" className="text-sm font-medium text-foreground">
                  Phạm vi dãy trọ
                </label>
                <select
                  id="send-building"
                  value={batchSendBuildingId}
                  onChange={(e) => setBatchSendBuildingId(e.target.value)}
                  className="w-full h-10 rounded-lg border border-input bg-background px-3 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                >
                  <option value="">Tất cả dãy phụ trách</option>
                  {buildings.map((b) => (
                    <option key={b.id} value={b.id}>
                      {b.name}
                    </option>
                  ))}
                </select>
              </div>
            </div>

            {batchSendResult && (
              <div className="rounded-xl border border-emerald-300 bg-emerald-50/70 dark:border-emerald-800 dark:bg-emerald-950/20 p-3.5 space-y-2 text-xs tabular-nums">
                <div className="flex items-center gap-2 font-semibold text-emerald-800 dark:text-emerald-200">
                  <CheckCircle2 className="h-4 w-4 text-emerald-600 shrink-0" />
                  <span>Hoàn tất phát hành kỳ {batchSendResult.billingMonth}</span>
                </div>
                <div className="grid grid-cols-3 gap-2 pt-1">
                  <div className="rounded-lg bg-background border border-border p-2">
                    <div className="text-muted-foreground">Đã phát hành</div>
                    <div className="text-base font-bold text-primary">
                      {batchSendResult.sentCount}
                    </div>
                  </div>
                  <div className="rounded-lg bg-background border border-border p-2">
                    <div className="text-muted-foreground">Thông báo</div>
                    <div className="text-base font-bold text-foreground">
                      {batchSendResult.notificationsCreated}
                    </div>
                  </div>
                  <div className="rounded-lg bg-background border border-border p-2">
                    <div className="text-muted-foreground">Email đã gửi</div>
                    <div className="text-base font-bold text-emerald-600">
                      {batchSendResult.emailsSent}
                    </div>
                  </div>
                </div>
              </div>
            )}

            <DialogFooter className="gap-2 pt-1">
              <Button
                type="button"
                variant="outline"
                onClick={() => setBatchSendDialogOpen(false)}
                className="min-h-[42px]"
              >
                Đóng
              </Button>
              <Button type="submit" disabled={sendingBatch} className="min-h-[42px] gap-1.5">
                {sendingBatch ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <Send className="h-4 w-4" />
                )}
                Phát hành ngay
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </AppShell>
  );
}

export default function InvoicesPage() {
  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER"]}>
      <InvoicesContent />
    </RoleGuard>
  );
}
