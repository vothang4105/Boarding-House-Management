"use client";

import * as React from "react";
import Link from "next/link";
import {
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
import { contractsApi, resolveMediaUrl } from "@/lib/api-client";
import { formatVND } from "@/lib/formatters";
import type { ContractListItem, ExpiringContractSummary } from "@/types/api";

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
  const [loading, setLoading] = React.useState(true);
  const [inlinePdfUrl, setInlinePdfUrl] = React.useState<string | null>(null);
  const [inlinePdfLoading, setInlinePdfLoading] = React.useState(false);
  const [previewOpen, setPreviewOpen] = React.useState(false);
  const [previewFiles, setPreviewFiles] = React.useState<PreviewFileItem[]>([]);

  React.useEffect(() => {
    let active = true;
    void Promise.all([
      contractsApi.list({ page: 1, pageSize: 10 }),
      contractsApi.getExpiringSoon(30).catch(() => null),
    ])
      .then(([res, expiringRes]) => {
        if (!active) return;
        if (expiringRes?.success && expiringRes.data) {
          setExpiringContracts(expiringRes.data);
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
                    <Badge variant={primaryContract.status === "ACTIVE" ? "success" : "outline"}>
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
                      <CardTitle className="text-base">Hóa đơn &amp; Thanh toán VietQR</CardTitle>
                    </div>
                    <Badge variant="outline">Chưa có hóa đơn</Badge>
                  </div>
                </CardHeader>
                <CardFooter className="pt-2">
                  <Button disabled variant="secondary" className="w-full sm:w-auto gap-2 min-h-[42px]">
                    <QrCode className="w-4 h-4" />
                    Thanh toán VietQR
                  </Button>
                </CardFooter>
              </Card>

              <Card className="flex flex-col justify-between">
                <CardHeader className="pb-2">
                  <div className="flex items-center justify-between gap-2">
                    <div className="flex items-center gap-2">
                      <Wrench className="w-5 h-5 text-primary" />
                      <CardTitle className="text-base">Báo cáo sự cố</CardTitle>
                    </div>
                    <Badge variant="outline">0 yêu cầu</Badge>
                  </div>
                </CardHeader>
                <CardFooter className="pt-2">
                  <Button disabled variant="secondary" className="w-full sm:w-auto gap-2 min-h-[42px]">
                    <Wrench className="w-4 h-4" />
                    Gửi yêu cầu mới
                  </Button>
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
      </AppShell>
    </RoleGuard>
  );
}
