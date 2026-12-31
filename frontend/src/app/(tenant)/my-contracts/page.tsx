"use client";

import * as React from "react";
import Link from "next/link";
import axios from "axios";
import { toast } from "sonner";
import {
  ArrowLeft,
  Bike,
  Calendar,
  Download,
  ExternalLink,
  FileText,
  Home,
  Loader2,
  Maximize2,
  RefreshCw,
  Users,
} from "lucide-react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import { ExpiringContractsBanner } from "@/components/contracts/ExpiringContractsBanner";
import { RoomElectricityHistoryPanel } from "@/components/electricity/RoomElectricityHistoryPanel";
import {
  FilePreviewModal,
  type PreviewFileItem,
} from "@/components/common/FilePreviewModal";
import { PdfInlineViewer } from "@/components/common/PdfInlineViewer";
import { Button } from "@/components/ui/button";
import { Badge } from "@/components/ui/badge";
import { contractsApi, resolveMediaUrl } from "@/lib/api-client";
import { formatVND } from "@/lib/formatters";
import type {
  ApiResponse,
  ContractDetail,
  ContractListItem,
  ContractStatusCode,
  ExpiringContractSummary,
} from "@/types/api";

function formatDateVN(isoDate?: string | null): string {
  if (!isoDate) return "—";
  const parts = isoDate.split("-");
  if (parts.length !== 3) return isoDate;
  return `${parts[2]}/${parts[1]}/${parts[0]}`;
}

function getStatusBadgeVariant(status: ContractStatusCode) {
  switch (status) {
    case "ACTIVE":
      return "success" as const;
    case "DRAFT":
      return "warning" as const;
    case "EXPIRED":
      return "outline" as const;
    case "TERMINATED":
      return "destructive" as const;
  }
}

function TenantContractsContent() {
  const [contracts, setContracts] = React.useState<ContractListItem[]>([]);
  const [expiringContracts, setExpiringContracts] = React.useState<ExpiringContractSummary[]>([]);
  const [selectedDetail, setSelectedDetail] = React.useState<ContractDetail | null>(null);
  const [loading, setLoading] = React.useState(true);
  const [detailLoading, setDetailLoading] = React.useState(false);

  const [inlinePdfUrl, setInlinePdfUrl] = React.useState<string | null>(null);
  const [inlinePdfLoading, setInlinePdfLoading] = React.useState(false);
  const [previewOpen, setPreviewOpen] = React.useState(false);
  const [previewFiles, setPreviewFiles] = React.useState<PreviewFileItem[]>([]);

  const loadInlinePdf = React.useCallback(async (contractId: string) => {
    setInlinePdfLoading(true);
    setInlinePdfUrl(null);
    try {
      const pdfRes = await contractsApi.getPdfUrl(contractId);
      if (pdfRes.success && pdfRes.data?.signedPdfUrl) {
        setInlinePdfUrl(resolveMediaUrl(pdfRes.data.signedPdfUrl));
      }
    } catch {
      setInlinePdfUrl(null);
    } finally {
      setInlinePdfLoading(false);
    }
  }, []);

  const loadDetail = React.useCallback(
    async (contractId: string) => {
      setDetailLoading(true);
      setInlinePdfUrl(null);
      try {
        const res = await contractsApi.getById(contractId);
        if (res.success && res.data) {
          setSelectedDetail(res.data);
          if (res.data.hasSignedPdf) {
            void loadInlinePdf(res.data.id);
          }
        }
      } catch (error) {
        if (axios.isAxiosError<ApiResponse<null>>(error)) {
          toast.error(error.response?.data?.message || "Không thể tải chi tiết hợp đồng.");
        } else {
          toast.error("Không thể tải chi tiết hợp đồng.");
        }
      } finally {
        setDetailLoading(false);
      }
    },
    [loadInlinePdf]
  );

  const loadContracts = React.useCallback(async () => {
    setLoading(true);
    try {
      const [res, expiringRes] = await Promise.all([
        contractsApi.list({ page: 1, pageSize: 50 }),
        contractsApi.getExpiringSoon(30).catch(() => null),
      ]);
      if (expiringRes?.success && expiringRes.data) {
        setExpiringContracts(expiringRes.data);
      }
      if (res.success && res.data) {
        const list = res.data.items;
        setContracts(list);
        if (list.length > 0) {
          const preferred = list.find((c) => c.status === "ACTIVE") ?? list[0];
          void loadDetail(preferred.id);
        } else {
          setSelectedDetail(null);
        }
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải danh sách hợp đồng.");
      } else {
        toast.error("Không thể tải danh sách hợp đồng.");
      }
    } finally {
      setLoading(false);
    }
  }, [loadDetail]);

  React.useEffect(() => {
    void loadContracts();
  }, [loadContracts]);

  const handleOpenFullscreenPdf = () => {
    if (!selectedDetail || !inlinePdfUrl) return;
    setPreviewFiles([
      {
        id: selectedDetail.id,
        url: inlinePdfUrl,
        title: `Hợp đồng ${selectedDetail.contractCode}`,
        type: "pdf",
      },
    ]);
    setPreviewOpen(true);
  };

  return (
    <AppShell title="Hợp đồng của tôi">
      <div className="space-y-5">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h1 className="text-2xl font-bold tracking-tight text-foreground">
            Hợp đồng của tôi
          </h1>
          <div className="flex items-center gap-2">
            <Button
              type="button"
              variant="outline"
              size="icon"
              aria-label="Làm mới"
              onClick={() => void loadContracts()}
              disabled={loading}
              className="h-11 w-11"
            >
              <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
            </Button>
            <Link href="/portal">
              <Button variant="outline" className="min-h-[44px] gap-1.5 text-xs">
                <ArrowLeft className="h-4 w-4" />
                Cổng cư dân
              </Button>
            </Link>
          </div>
        </div>

        <ExpiringContractsBanner
          items={expiringContracts}
          mode="tenant"
          onSelectContract={(contractId) => void loadDetail(contractId)}
        />

        {loading ? (
          <div className="rounded-xl border border-border bg-card py-16 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
            Đang tải...
          </div>
        ) : contracts.length === 0 ? (
          <div className="rounded-xl border border-dashed border-border bg-card py-14 text-center space-y-2 px-4">
            <FileText className="h-9 w-9 mx-auto text-muted-foreground/70" />
            <p className="text-sm font-semibold text-foreground">Chưa có hợp đồng</p>
          </div>
        ) : (
          <div className="grid grid-cols-1 lg:grid-cols-12 gap-5 items-start">
            {/* Danh sách hợp đồng */}
            <div className="lg:col-span-4 space-y-3">
              {contracts.map((item) => {
                const isSelected = selectedDetail?.id === item.id;
                return (
                  <button
                    key={item.id}
                    type="button"
                    onClick={() => void loadDetail(item.id)}
                    className={`w-full text-left rounded-xl border bg-card p-4 transition-all space-y-2 ${
                      isSelected
                        ? "border-primary ring-2 ring-primary/20 shadow-sm"
                        : "border-border hover:border-primary/50"
                    }`}
                  >
                    <div className="flex items-start justify-between gap-2">
                      <div>
                        <div className="font-mono text-xs font-bold text-primary">
                          {item.contractCode}
                        </div>
                        <div className="font-bold text-base text-foreground mt-0.5">
                          Phòng {item.roomNumber}
                        </div>
                        <div className="text-xs text-muted-foreground">{item.buildingName}</div>
                      </div>
                      <Badge variant={getStatusBadgeVariant(item.status)}>
                        {item.statusLabel}
                      </Badge>
                    </div>

                    <div className="flex items-center justify-between gap-2 text-xs text-muted-foreground tabular-nums pt-1">
                      <span className="inline-flex items-center gap-1">
                        <Calendar className="h-3.5 w-3.5" />
                        {formatDateVN(item.startDate)} &rarr; {formatDateVN(item.endDate)}
                      </span>
                      <span className="font-bold text-foreground">
                        {formatVND(item.monthlyRent)}
                      </span>
                    </div>
                  </button>
                );
              })}
            </div>

            {/* Chi tiết hợp đồng + PDF nhúng trực tiếp */}
            <div className="lg:col-span-8 rounded-2xl border border-border bg-card p-5 space-y-5 shadow-sm">
              {detailLoading || !selectedDetail ? (
                <div className="py-16 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
                  <Loader2 className="h-5 w-5 animate-spin text-primary" />
                  Đang tải...
                </div>
              ) : (
                <>
                  <div
                    className="rounded-xl p-4 sm:p-5 text-white flex flex-wrap items-end justify-between gap-3"
                    style={{ backgroundColor: "var(--sidebar)" }}
                  >
                    <div>
                      <div className="inline-flex items-center gap-1.5 text-xs text-teal-200">
                        <Home className="h-3.5 w-3.5" />
                        <span>{selectedDetail.room.buildingName}</span>
                      </div>
                      <h2 className="text-xl font-bold mt-1">
                        Phòng {selectedDetail.room.roomNumber} · {selectedDetail.contractCode}
                      </h2>
                    </div>
                    <div className="text-right">
                      <div className="text-2xl font-bold tabular-nums">
                        {formatVND(selectedDetail.monthlyRent)}
                        <span className="text-xs font-normal text-teal-200/80">/tháng</span>
                      </div>
                    </div>
                  </div>

                  {/* PDF hiển thị trực tiếp ngay trên màn hình */}
                  {selectedDetail.hasSignedPdf && (
                    <div className="rounded-xl border border-border overflow-hidden bg-background">
                      <div className="px-3.5 py-2.5 border-b border-border bg-muted/40 flex flex-wrap items-center justify-between gap-2 text-xs">
                        <div className="flex items-center gap-2 min-w-0">
                          <FileText className="h-4 w-4 text-primary shrink-0" />
                          <span className="font-semibold text-foreground truncate">
                            Hợp đồng {selectedDetail.contractCode}.pdf
                          </span>
                        </div>
                        {inlinePdfUrl && (
                          <div className="flex items-center gap-1.5 shrink-0">
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              onClick={handleOpenFullscreenPdf}
                              className="h-8 gap-1 text-xs"
                            >
                              <Maximize2 className="h-3.5 w-3.5" />
                              Toàn màn hình
                            </Button>
                            <a
                              href={inlinePdfUrl}
                              download={`${selectedDetail.contractCode}.pdf`}
                              target="_blank"
                              rel="noopener noreferrer"
                              className="inline-flex h-8 items-center gap-1 rounded-md border border-input bg-background px-2.5 text-xs font-medium hover:bg-accent"
                            >
                              <Download className="h-3.5 w-3.5" />
                              Tải xuống
                            </a>
                            <a
                              href={inlinePdfUrl}
                              target="_blank"
                              rel="noopener noreferrer"
                              className="inline-flex h-8 items-center gap-1 rounded-md border border-input bg-background px-2.5 text-xs font-medium hover:bg-accent"
                            >
                              <ExternalLink className="h-3.5 w-3.5" />
                              Tab mới
                            </a>
                          </div>
                        )}
                      </div>

                      {inlinePdfLoading ? (
                        <div className="h-[460px] flex flex-col items-center justify-center gap-2 text-xs text-muted-foreground">
                          <Loader2 className="h-5 w-5 animate-spin text-primary" />
                          Đang tải PDF...
                        </div>
                      ) : inlinePdfUrl ? (
                        <PdfInlineViewer
                          url={inlinePdfUrl}
                          title={`Hợp đồng ${selectedDetail.contractCode}`}
                          fileName={`${selectedDetail.contractCode}.pdf`}
                          className="w-full h-[540px] sm:h-[640px] border-0 bg-white"
                        />
                      ) : (
                        <div className="py-10 text-center text-xs text-muted-foreground space-y-2">
                          <p>Không thể tải PDF.</p>
                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            onClick={() => void loadInlinePdf(selectedDetail.id)}
                          >
                            Tải lại
                          </Button>
                        </div>
                      )}
                    </div>
                  )}

                  {/* Thông số chính */}
                  <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 text-xs">
                    <div className="rounded-xl border border-border bg-muted/30 p-3">
                      <div className="text-muted-foreground">Tiền cọc</div>
                      <div className="font-bold text-sm text-foreground mt-0.5 tabular-nums">
                        {formatVND(selectedDetail.depositAmount)}
                      </div>
                    </div>
                    <div className="rounded-xl border border-border bg-muted/30 p-3">
                      <div className="text-muted-foreground">Thời hạn</div>
                      <div className="font-semibold text-foreground mt-0.5 tabular-nums">
                        {formatDateVN(selectedDetail.startDate)}
                      </div>
                      <div className="text-muted-foreground tabular-nums">
                        &rarr; {formatDateVN(selectedDetail.endDate)}
                      </div>
                    </div>
                    <div className="rounded-xl border border-border bg-muted/30 p-3">
                      <div className="text-muted-foreground">Sĩ số</div>
                      <div className="font-bold text-sm text-foreground mt-0.5 inline-flex items-center gap-1 tabular-nums">
                        <Users className="h-3.5 w-3.5 text-primary" />
                        {selectedDetail.currentOccupants}/{selectedDetail.maxOccupants}
                      </div>
                    </div>
                    <div className="rounded-xl border border-border bg-muted/30 p-3">
                      <div className="text-muted-foreground">Xe máy</div>
                      <div className="font-bold text-sm text-foreground mt-0.5 inline-flex items-center gap-1 tabular-nums">
                        <Bike className="h-3.5 w-3.5 text-primary" />
                        {selectedDetail.vehicleCount} xe
                      </div>
                    </div>
                  </div>

                  {/* Đại diện & thành viên */}
                  <div className="space-y-3 text-xs">
                    <div className="rounded-xl border border-border p-3.5 space-y-1">
                      <div className="font-semibold text-foreground">Người đại diện</div>
                      <div>
                        <strong>{selectedDetail.representativeTenant.fullName}</strong> ·{" "}
                        <span className="tabular-nums">{selectedDetail.representativeTenant.phoneNumber}</span> ·{" "}
                        <span className="font-mono tabular-nums">{selectedDetail.representativeTenant.identityNumber}</span>
                      </div>
                    </div>

                    {selectedDetail.members.length > 0 && (
                      <div className="space-y-1.5">
                        <div className="font-semibold text-muted-foreground">
                          Người ở cùng
                        </div>
                        <div className="rounded-xl border border-border divide-y divide-border">
                          {selectedDetail.members.map((m) => (
                            <div
                              key={m.id}
                              className="px-3.5 py-2.5 flex items-center justify-between gap-2"
                            >
                              <div>
                                <span className="font-semibold text-foreground">{m.fullName}</span>
                                {m.relationship && (
                                  <span className="text-muted-foreground"> · {m.relationship}</span>
                                )}
                                {m.phoneNumber && (
                                  <span className="text-muted-foreground tabular-nums"> · {m.phoneNumber}</span>
                                )}
                              </div>
                              <span className="text-muted-foreground tabular-nums">
                                {formatDateVN(m.joinedAt)}
                              </span>
                            </div>
                          ))}
                        </div>
                      </div>
                    )}
                  </div>

                  {/* Lịch sử tiêu thụ điện 12 tháng & Dự toán chi phí dịch vụ */}
                  <RoomElectricityHistoryPanel roomId={selectedDetail.room.id} />
                </>
              )}
            </div>
          </div>
        )}
      </div>

      <FilePreviewModal
        open={previewOpen}
        onOpenChange={setPreviewOpen}
        files={previewFiles}
        initialIndex={0}
      />
    </AppShell>
  );
}

export default function TenantContractsPage() {
  return (
    <RoleGuard allowedRoles={["TENANT"]}>
      <React.Suspense
        fallback={
          <div className="min-h-screen flex items-center justify-center bg-background">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
          </div>
        }
      >
        <TenantContractsContent />
      </React.Suspense>
    </RoleGuard>
  );
}
