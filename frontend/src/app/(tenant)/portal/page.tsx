"use client";

import * as React from "react";
import Link from "next/link";
import {
  AlertTriangle,
  ArrowRight,
  BedDouble,
  Download,
  ExternalLink,
  FileText,
  Loader2,
  Maximize2,
  QrCode,
  Receipt,
  Wrench,
} from "lucide-react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import { ExpiringContractsBanner } from "@/components/contracts/ExpiringContractsBanner";
import { InvoiceQrPaymentModal } from "@/components/invoices/InvoiceQrPaymentModal";
import { OnScreenRemindersBanner } from "@/components/notifications/OnScreenRemindersBanner";
import {
  FilePreviewModal,
  type PreviewFileItem,
} from "@/components/common/FilePreviewModal";
import { useAuth } from "@/providers/AuthProvider";
import {
  Card,
  CardContent,
  CardFooter,
  CardHeader,
  CardTitle,
} from "@/components/ui/card";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  contractsApi,
  invoicesApi,
  notificationsApi,
  resolveMediaUrl,
  ticketsApi,
} from "@/lib/api-client";
import { formatVND } from "@/lib/formatters";
import type {
  ContractListItem,
  ExpiringContractSummary,
  InvoiceSummary,
  NotificationItem,
  TicketSummary,
} from "@/types/api";

function formatDateVN(isoDate?: string | null): string {
  if (!isoDate) return "—";
  const parts = isoDate.split("-");
  if (parts.length !== 3) return isoDate;
  return `${parts[2]}/${parts[1]}/${parts[0]}`;
}

export default function TenantPortalPage() {
  const { user } = useAuth();
  const [contracts, setContracts] = React.useState<ContractListItem[]>([]);
  const [expiringContracts, setExpiringContracts] = React.useState<ExpiringContractSummary[]>([]);
  const [invoices, setInvoices] = React.useState<InvoiceSummary[]>([]);
  const [tickets, setTickets] = React.useState<TicketSummary[]>([]);
  const [unreadTicketNotifications, setUnreadTicketNotifications] = React.useState<NotificationItem[]>([]);
  const [loading, setLoading] = React.useState(true);
  const [inlinePdfUrl, setInlinePdfUrl] = React.useState<string | null>(null);
  const [inlinePdfLoading, setInlinePdfLoading] = React.useState(false);
  const [previewOpen, setPreviewOpen] = React.useState(false);
  const [previewFiles, setPreviewFiles] = React.useState<PreviewFileItem[]>([]);
  const [qrInvoiceId, setQrInvoiceId] = React.useState<string | null>(null);
  const [qrOpen, setQrOpen] = React.useState(false);

  const reloadInvoices = React.useCallback(async () => {
    try {
      const invoicesRes = await invoicesApi.list({ page: 1, pageSize: 10 });
      if (invoicesRes.success && invoicesRes.data) {
        setInvoices(invoicesRes.data.invoices.items);
      }
    } catch {
      // Bỏ qua lỗi làm mới
    }
  }, []);

  React.useEffect(() => {
    let active = true;
    void Promise.all([
      contractsApi.list({ page: 1, pageSize: 10 }),
      contractsApi.getExpiringSoon(30).catch(() => null),
      invoicesApi.list({ page: 1, pageSize: 10 }).catch(() => null),
      ticketsApi.list({ page: 1, pageSize: 10 }).catch(() => null),
      notificationsApi.list({ unreadOnly: true, page: 1, pageSize: 10 }).catch(() => null),
    ])
      .then(([res, expiringRes, invoicesRes, ticketsRes, notifRes]) => {
        if (!active) return;
        if (expiringRes?.success && expiringRes.data) {
          setExpiringContracts(expiringRes.data);
        }
        if (invoicesRes?.success && invoicesRes.data) {
          setInvoices(invoicesRes.data.invoices.items);
        }
        if (ticketsRes?.success && ticketsRes.data) {
          setTickets(ticketsRes.data.items);
        }
        if (notifRes?.success && notifRes.data) {
          setUnreadTicketNotifications(
            notifRes.data.page.items.filter(
              (item) => item.type === "TICKET" || item.type === "SYSTEM"
            )
          );
        }
        if (!res.success || !res.data) return;
        const list = res.data.items;
        setContracts(list);
        const primary = list.find((c) => c.status === "ACTIVE") ?? list[0] ?? null;
        if (primary?.hasSignedPdf) {
          setInlinePdfLoading(true);
          void contractsApi
            .getPdfUrl(primary.id)
            .then((pdfRes) => {
              if (active && pdfRes.success && pdfRes.data?.signedPdfUrl) {
                setInlinePdfUrl(resolveMediaUrl(pdfRes.data.signedPdfUrl));
              }
            })
            .catch(() => {
              if (active) setInlinePdfUrl(null);
            })
            .finally(() => {
              if (active) setInlinePdfLoading(false);
            });
        }
      })
      .catch(() => {
        // Giữ trạng thái rỗng nếu chưa có hợp đồng
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  const primaryContract = React.useMemo(
    () => contracts.find((c) => c.status === "ACTIVE") ?? contracts[0] ?? null,
    [contracts]
  );

  const unpaidInvoices = React.useMemo(
    () => invoices.filter((i) => i.status === "SENT" || i.status === "OVERDUE"),
    [invoices]
  );

  const latestInvoice = React.useMemo(
    () => unpaidInvoices[0] ?? invoices[0] ?? null,
    [unpaidInvoices, invoices]
  );

  const openTicketsCount = React.useMemo(
    () => tickets.filter((t) => t.status === "NEW" || t.status === "IN_PROGRESS").length,
    [tickets]
  );

  const latestTicket = tickets[0] ?? null;

  const handleOpenFullscreenPdf = () => {
    if (!primaryContract || !inlinePdfUrl) return;
    setPreviewFiles([
      {
        id: primaryContract.id,
        url: inlinePdfUrl,
        title: `Hợp đồng ${primaryContract.contractCode}`,
        type: "pdf",
      },
    ]);
    setPreviewOpen(true);
  };

  return (
    <RoleGuard allowedRoles={["TENANT"]}>
      <AppShell title="Cổng cư dân">
        <div className="space-y-6">
          <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
            <div>
              <h1 className="text-2xl font-bold tracking-tight text-foreground">
                Xin chào, {user?.fullName ?? "Cư dân"}
              </h1>
              {!loading && primaryContract && (
                <p className="text-sm text-muted-foreground mt-0.5">
                  Phòng <span className="font-semibold text-primary">{primaryContract.roomNumber}</span> · {primaryContract.buildingName}
                </p>
              )}
            </div>
            <Link href="/my-contracts">
              <Button variant="outline" size="sm" className="min-h-[42px] gap-2">
                <FileText className="w-4 h-4" />
                Hợp đồng của tôi
              </Button>
            </Link>
          </div>

          <ExpiringContractsBanner items={expiringContracts} mode="tenant" />

          <OnScreenRemindersBanner
            mode="tenant"
            notifications={unreadTicketNotifications}
            onMarkedRead={(id) =>
              setUnreadTicketNotifications((prev) => prev.filter((item) => item.id !== id))
            }
          />

          {unpaidInvoices.length > 0 && (
            <section
              aria-label="Nhắc hóa đơn chưa thanh toán"
              className="rounded-xl border border-amber-300 bg-amber-50/80 px-4 py-3.5 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3"
            >
              <div className="flex items-start gap-2.5">
                <AlertTriangle className="h-5 w-5 text-amber-600 shrink-0 mt-0.5" />
                <div className="space-y-0.5 text-sm tabular-nums">
                  <div className="font-bold text-foreground">
                    Bạn có {unpaidInvoices.length} hóa đơn cần thanh toán ·{" "}
                    <span className="text-primary">
                      {formatVND(unpaidInvoices.reduce((sum, i) => sum + i.totalAmount, 0))}
                    </span>
                  </div>
                  <div className="text-xs text-muted-foreground">
                    Kỳ gần nhất: {unpaidInvoices[0].invoiceCode} · Hạn thanh toán{" "}
                    {formatDateVN(unpaidInvoices[0].dueDate)}
                  </div>
                </div>
              </div>
              <div className="flex flex-wrap items-center gap-2 shrink-0">
                <Button
                  size="sm"
                  onClick={() => {
                    setQrInvoiceId(unpaidInvoices[0].id);
                    setQrOpen(true);
                  }}
                  className="min-h-[40px] gap-1.5"
                >
                  <QrCode className="w-4 h-4" />
                  Thanh toán VietQR
                </Button>
                <Link href="/my-invoices">
                  <Button size="sm" variant="outline" className="min-h-[40px] gap-1.5">
                    <Receipt className="w-4 h-4" />
                    Xem hóa đơn
                  </Button>
                </Link>
              </div>
            </section>
          )}

          <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
            {/* Hợp đồng hiện tại */}
            <Card className="flex flex-col justify-between">
              <CardHeader className="pb-3">
                <div className="flex items-center justify-between gap-2">
                  <div className="flex items-center gap-2">
                    <BedDouble className="w-5 h-5 text-primary" />
                    <CardTitle className="text-base">Hợp đồng thuê phòng</CardTitle>
                  </div>
                  {primaryContract && (
                    <Badge
                      variant={primaryContract.status === "ACTIVE" ? "success" : "outline"}
                      className="whitespace-nowrap shrink-0"
                    >
                      {primaryContract.statusLabel}
                    </Badge>
                  )}
                </div>
              </CardHeader>

              <CardContent className="space-y-2 text-sm">
                {loading ? (
                  <div className="py-6 flex items-center justify-center gap-2 text-muted-foreground">
                    <Loader2 className="h-4 w-4 animate-spin text-primary" />
                    Đang tải...
                  </div>
                ) : primaryContract ? (
                  <>
                    <div className="flex justify-between gap-2">
                      <span className="text-muted-foreground">Mã hợp đồng</span>
                      <span className="font-mono font-semibold text-foreground">
                        {primaryContract.contractCode}
                      </span>
                    </div>
                    <div className="flex justify-between gap-2 tabular-nums">
                      <span className="text-muted-foreground">Thời hạn</span>
                      <span className="font-medium text-foreground">
                        {formatDateVN(primaryContract.startDate)} &rarr; {formatDateVN(primaryContract.endDate)}
                      </span>
                    </div>
                    <div className="flex justify-between gap-2 tabular-nums">
                      <span className="text-muted-foreground">Giá thuê</span>
                      <span className="font-bold text-primary">
                        {formatVND(primaryContract.monthlyRent)}/tháng
                      </span>
                    </div>
                    <div className="flex justify-between gap-2 tabular-nums">
                      <span className="text-muted-foreground">Tiền cọc</span>
                      <span className="font-medium text-foreground">
                        {formatVND(primaryContract.depositAmount)}
                      </span>
                    </div>
                  </>
                ) : (
                  <p className="text-muted-foreground py-3">Chưa có hợp đồng.</p>
                )}
              </CardContent>

              <CardFooter>
                <Link href="/my-contracts" className="w-full sm:w-auto">
                  <Button variant="outline" className="w-full gap-1.5 min-h-[44px]">
                    Chi tiết hợp đồng
                    <ArrowRight className="w-4 h-4" />
                  </Button>
                </Link>
              </CardFooter>
            </Card>

            {/* Hóa đơn & Sự cố */}
            <div className="grid grid-cols-1 gap-4">
              <Card className="flex flex-col justify-between">
                <CardHeader className="pb-2">
                  <div className="flex items-center justify-between gap-2">
                    <div className="flex items-center gap-2">
                      <Receipt className="w-5 h-5 text-primary" />
                      <CardTitle className="text-base">Hóa đơn &amp; Thanh toán</CardTitle>
                    </div>
                    {latestInvoice ? (
                      <Badge
                        variant={
                          latestInvoice.status === "PAID"
                            ? "success"
                            : latestInvoice.status === "OVERDUE"
                              ? "destructive"
                              : "info"
                        }
                        className="whitespace-nowrap shrink-0"
                      >
                        {latestInvoice.status === "PAID"
                          ? "Đã thanh toán"
                          : latestInvoice.status === "OVERDUE"
                            ? "Quá hạn"
                            : "Chờ thanh toán"}
                      </Badge>
                    ) : (
                      <Badge variant="outline">Chưa có hóa đơn</Badge>
                    )}
                  </div>
                </CardHeader>
                {latestInvoice && (
                  <CardContent className="space-y-1.5 text-xs tabular-nums pb-2">
                    <div className="flex justify-between gap-2">
                      <span className="text-muted-foreground">Mã hóa đơn</span>
                      <span className="font-mono font-semibold text-foreground">
                        {latestInvoice.invoiceCode}
                      </span>
                    </div>
                    <div className="flex justify-between gap-2">
                      <span className="text-muted-foreground">Hạn thanh toán</span>
                      <span className="font-medium text-foreground">
                        {formatDateVN(latestInvoice.dueDate)}
                      </span>
                    </div>
                    <div className="flex justify-between gap-2">
                      <span className="text-muted-foreground">Tổng tiền</span>
                      <span className="font-bold text-sm text-primary">
                        {formatVND(latestInvoice.totalAmount)}
                      </span>
                    </div>
                  </CardContent>
                )}
                <CardFooter className="pt-2 flex flex-wrap gap-2">
                  {unpaidInvoices.length > 0 && (
                    <Button
                      type="button"
                      onClick={() => {
                        setQrInvoiceId(unpaidInvoices[0].id);
                        setQrOpen(true);
                      }}
                      className="w-full sm:w-auto gap-1.5 min-h-[42px]"
                    >
                      <QrCode className="w-4 h-4" />
                      Thanh toán VietQR
                    </Button>
                  )}
                  <Link href="/my-invoices" className="w-full sm:w-auto">
                    <Button
                      variant="outline"
                      className="w-full sm:w-auto gap-1.5 min-h-[42px]"
                    >
                      <Receipt className="w-4 h-4" />
                      Xem hóa đơn
                      <ArrowRight className="w-4 h-4" />
                    </Button>
                  </Link>
                </CardFooter>
              </Card>

              <Card className="flex flex-col justify-between">
                <CardHeader className="pb-2">
                  <div className="flex items-center justify-between gap-2">
                    <div className="flex items-center gap-2">
                      <Wrench className="w-5 h-5 text-primary" />
                      <CardTitle className="text-base">Báo cáo sự cố</CardTitle>
                    </div>
                    <Badge variant={openTicketsCount > 0 ? "warning" : "outline"} className="tabular-nums">
                      {openTicketsCount > 0
                        ? `${openTicketsCount} đang xử lý`
                        : `${tickets.length} yêu cầu`}
                    </Badge>
                  </div>
                </CardHeader>
                {latestTicket && (
                  <CardContent className="space-y-1.5 text-xs pb-2">
                    <div className="flex justify-between gap-2">
                      <span className="text-muted-foreground">Phiếu gần nhất</span>
                      <span className="font-mono font-semibold text-foreground">
                        {latestTicket.ticketCode}
                      </span>
                    </div>
                    <div className="flex justify-between gap-2">
                      <span className="text-muted-foreground shrink-0">Tiêu đề</span>
                      <span className="font-medium text-foreground truncate text-right">
                        {latestTicket.title}
                      </span>
                    </div>
                    <div className="flex justify-between gap-2">
                      <span className="text-muted-foreground">Trạng thái</span>
                      <span className="font-semibold text-primary">
                        {latestTicket.statusLabel}
                      </span>
                    </div>
                  </CardContent>
                )}
                <CardFooter className="pt-2 flex flex-wrap gap-2">
                  <Link href="/my-tickets?new=1" className="w-full sm:w-auto">
                    <Button className="w-full sm:w-auto gap-2 min-h-[42px]">
                      <Wrench className="w-4 h-4" />
                      Gửi yêu cầu mới
                    </Button>
                  </Link>
                  <Link href="/my-tickets" className="w-full sm:w-auto">
                    <Button variant="outline" className="w-full sm:w-auto gap-1.5 min-h-[42px]">
                      Danh sách sự cố
                      <ArrowRight className="w-4 h-4" />
                    </Button>
                  </Link>
                </CardFooter>
              </Card>
            </div>

            {/* Bản PDF hợp đồng hiển thị trực tiếp ngay trên màn hình */}
            {primaryContract?.hasSignedPdf && (
              <Card className="lg:col-span-2 overflow-hidden">
                <CardHeader className="py-3 border-b border-border bg-muted/30">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <CardTitle className="text-sm font-semibold flex items-center gap-2">
                      <FileText className="w-4 h-4 text-primary" />
                      Hợp đồng {primaryContract.contractCode}.pdf
                    </CardTitle>
                    {inlinePdfUrl && (
                      <div className="flex flex-wrap items-center gap-1.5">
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          onClick={handleOpenFullscreenPdf}
                          className="h-8 gap-1 text-xs"
                        >
                          <Maximize2 className="w-3.5 w-3.5" />
                          Toàn màn hình
                        </Button>
                        <a
                          href={inlinePdfUrl}
                          download={`${primaryContract.contractCode}.pdf`}
                          className="inline-flex h-8 items-center gap-1 rounded-md border border-input bg-background px-2.5 text-xs font-medium hover:bg-accent"
                        >
                          <Download className="w-3.5 w-3.5" />
                          Tải xuống
                        </a>
                        <a
                          href={inlinePdfUrl}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex h-8 items-center gap-1 rounded-md border border-input bg-background px-2.5 text-xs font-medium hover:bg-accent"
                        >
                          <ExternalLink className="w-3.5 w-3.5" />
                          Tab mới
                        </a>
                      </div>
                    )}
                  </div>
                </CardHeader>
                <CardContent className="p-0">
                  {inlinePdfLoading ? (
                    <div className="h-[460px] flex flex-col items-center justify-center gap-2 text-xs text-muted-foreground">
                      <Loader2 className="h-5 w-5 animate-spin text-primary" />
                      Đang tải PDF...
                    </div>
                  ) : inlinePdfUrl ? (
                    <iframe
                      src={inlinePdfUrl}
                      title={primaryContract.contractCode}
                      className="w-full h-[540px] border-0 bg-white"
                    />
                  ) : (
                    <div className="py-10 text-center text-xs text-muted-foreground">
                      Không thể hiển thị PDF.
                    </div>
                  )}
                </CardContent>
              </Card>
            )}
          </div>
        </div>

        <FilePreviewModal
          open={previewOpen}
          onOpenChange={setPreviewOpen}
          files={previewFiles}
          initialIndex={0}
        />

        <InvoiceQrPaymentModal
          invoiceId={qrInvoiceId}
          open={qrOpen}
          onOpenChange={setQrOpen}
          onPaid={() => void reloadInvoices()}
        />
      </AppShell>
    </RoleGuard>
  );
}
