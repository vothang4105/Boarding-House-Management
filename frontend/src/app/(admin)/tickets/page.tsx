"use client";

import * as React from "react";
import axios from "axios";
import { toast } from "sonner";
import {
  AlertCircle,
  AlertTriangle,
  Building2,
  Camera,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Clock,
  Eye,
  Loader2,
  Lock,
  MessageSquare,
  Phone,
  Play,
  RefreshCw,
  RotateCcw,
  Search,
  Send,
  Star,
  Wrench,
} from "lucide-react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import {
  FilePreviewModal,
  type PreviewFileItem,
} from "@/components/common/FilePreviewModal";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { buildingsApi, resolveMediaUrl, ticketsApi } from "@/lib/api-client";
import { formatDateTimeVN } from "@/lib/formatters";
import type {
  ApiResponse,
  BuildingItem,
  PagedResponse,
  TicketDetail,
  TicketSeverityCode,
  TicketStatusCode,
  TicketSummary,
} from "@/types/api";

const STATUS_FILTER_OPTIONS: Array<{ value: TicketStatusCode | ""; label: string }> = [
  { value: "", label: "Tất cả" },
  { value: "NEW", label: "Mới" },
  { value: "IN_PROGRESS", label: "Đang xử lý" },
  { value: "RESOLVED", label: "Đã xử lý" },
  { value: "CLOSED", label: "Đã đóng" },
];

const SEVERITY_FILTER_OPTIONS: Array<{ value: TicketSeverityCode | ""; label: string }> = [
  { value: "", label: "Mọi mức độ" },
  { value: "URGENT", label: "Khẩn cấp" },
  { value: "HIGH", label: "Cao" },
  { value: "MEDIUM", label: "Trung bình" },
  { value: "LOW", label: "Thấp" },
];

function getStatusBadgeMeta(status: TicketStatusCode): {
  label: string;
  variant: "info" | "warning" | "success" | "secondary";
} {
  switch (status) {
    case "NEW":
      return { label: "Mới", variant: "info" };
    case "IN_PROGRESS":
      return { label: "Đang xử lý", variant: "warning" };
    case "RESOLVED":
      return { label: "Đã xử lý", variant: "success" };
    case "CLOSED":
      return { label: "Đã đóng", variant: "secondary" };
  }
}

function getSeverityBadgeMeta(severity: TicketSeverityCode): {
  label: string;
  variant: "outline" | "info" | "warning" | "destructive";
} {
  switch (severity) {
    case "LOW":
      return { label: "Thấp", variant: "outline" };
    case "MEDIUM":
      return { label: "Trung bình", variant: "info" };
    case "HIGH":
      return { label: "Cao", variant: "warning" };
    case "URGENT":
      return { label: "Khẩn cấp", variant: "destructive" };
  }
}

function getRoleBadgeLabel(role: string): string {
  switch (role) {
    case "OWNER":
      return "Chủ trọ";
    case "MANAGER":
      return "Quản lý";
    default:
      return "Khách thuê";
  }
}

function AdminTicketsContent() {
  const [buildings, setBuildings] = React.useState<BuildingItem[]>([]);
  const [selectedBuildingId, setSelectedBuildingId] = React.useState("");
  const [selectedStatus, setSelectedStatus] = React.useState<TicketStatusCode | "">("");
  const [selectedSeverity, setSelectedSeverity] = React.useState<TicketSeverityCode | "">("");
  const [searchInput, setSearchInput] = React.useState("");
  const [appliedSearch, setAppliedSearch] = React.useState("");
  const [page, setPage] = React.useState(1);

  const [paged, setPaged] = React.useState<PagedResponse<TicketSummary> | null>(null);
  const [loading, setLoading] = React.useState(true);

  const [detailOpen, setDetailOpen] = React.useState(false);
  const [detailLoading, setDetailLoading] = React.useState(false);
  const [selectedDetail, setSelectedDetail] = React.useState<TicketDetail | null>(null);
  const [detailLoadedAtMs, setDetailLoadedAtMs] = React.useState<number>(0);
  const [updatingStatus, setUpdatingStatus] = React.useState(false);

  const [commentInput, setCommentInput] = React.useState("");
  const [sendingComment, setSendingComment] = React.useState(false);

  const [previewOpen, setPreviewOpen] = React.useState(false);
  const [previewFiles, setPreviewFiles] = React.useState<PreviewFileItem[]>([]);
  const [previewIndex, setPreviewIndex] = React.useState(0);

  React.useEffect(() => {
    let active = true;
    void buildingsApi
      .list()
      .then((res) => {
        if (active && res.success && res.data) {
          setBuildings(res.data);
        }
      })
      .catch(() => {
        // Bỏ qua lỗi nạp danh sách dãy
      });
    return () => {
      active = false;
    };
  }, []);

  const loadTickets = React.useCallback(async () => {
    setLoading(true);
    try {
      const res = await ticketsApi.list({
        buildingId: selectedBuildingId || undefined,
        status: selectedStatus || undefined,
        severity: selectedSeverity || undefined,
        search: appliedSearch || undefined,
        page,
        pageSize: 15,
      });
      if (res.success && res.data) {
        setPaged(res.data);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải danh sách sự cố.");
      } else {
        toast.error("Không thể tải danh sách sự cố.");
      }
    } finally {
      setLoading(false);
    }
  }, [selectedBuildingId, selectedStatus, selectedSeverity, appliedSearch, page]);

  React.useEffect(() => {
    void loadTickets();
  }, [loadTickets]);

  React.useEffect(() => {
    if (!detailOpen) return;
    setDetailLoadedAtMs(Date.now());
  }, [detailOpen, selectedDetail]);

  const handleOpenDetail = async (ticketId: string) => {
    setDetailOpen(true);
    setDetailLoading(true);
    setSelectedDetail(null);
    setCommentInput("");
    try {
      const res = await ticketsApi.getById(ticketId);
      if (res.success && res.data) {
        setSelectedDetail(res.data);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải chi tiết sự cố.");
      } else {
        toast.error("Không thể tải chi tiết sự cố.");
      }
      setDetailOpen(false);
    } finally {
      setDetailLoading(false);
    }
  };

  const handleTransitionStatus = async (targetStatus: TicketStatusCode) => {
    if (!selectedDetail) return;
    setUpdatingStatus(true);
    try {
      const res = await ticketsApi.updateStatus(selectedDetail.id, { status: targetStatus });
      if (res.success && res.data) {
        setSelectedDetail(res.data);
        toast.success(res.message || "Đã cập nhật trạng thái phiếu.");
        await loadTickets();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể cập nhật trạng thái.");
      } else {
        toast.error("Không thể cập nhật trạng thái.");
      }
    } finally {
      setUpdatingStatus(false);
    }
  };

  const handleSubmitComment = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!selectedDetail) return;
    const trimmed = commentInput.trim();
    if (!trimmed) {
      toast.error("Vui lòng nhập nội dung phản hồi.");
      return;
    }

    setSendingComment(true);
    try {
      const res = await ticketsApi.addComment(selectedDetail.id, { content: trimmed });
      if (res.success && res.data) {
        const added = res.data;
        setSelectedDetail((prev) =>
          prev
            ? {
                ...prev,
                updatedAt: added.createdAt,
                comments: [...prev.comments, added],
              }
            : prev
        );
        setCommentInput("");
        toast.success("Đã gửi bình luận.");
        await loadTickets();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể gửi bình luận.");
      } else {
        toast.error("Không thể gửi bình luận.");
      }
    } finally {
      setSendingComment(false);
    }
  };

  const handleOpenImagePreview = (detail: TicketDetail, index: number) => {
    const items: PreviewFileItem[] = detail.images.map((img) => ({
      id: `${detail.id}-img-${img.index}`,
      url: resolveMediaUrl(img.signedUrl),
      title: `${detail.ticketCode} · Ảnh ${img.index}`,
      type: "image",
    }));
    setPreviewFiles(items);
    setPreviewIndex(index);
    setPreviewOpen(true);
  };

  const handleSearchSubmit = (event: React.FormEvent) => {
    event.preventDefault();
    setPage(1);
    setAppliedSearch(searchInput.trim());
  };

  const items = React.useMemo(() => paged?.items ?? [], [paged]);
  const totalCount = paged?.totalCount ?? 0;
  const newCount = React.useMemo(
    () => items.filter((item) => item.status === "NEW").length,
    [items]
  );
  const inProgressCount = React.useMemo(
    () => items.filter((item) => item.status === "IN_PROGRESS").length,
    [items]
  );
  const urgentOpenCount = React.useMemo(
    () =>
      items.filter(
        (item) =>
          item.severity === "URGENT" &&
          (item.status === "NEW" || item.status === "IN_PROGRESS")
      ).length,
    [items]
  );

  return (
    <AppShell title="Sự cố & Sửa chữa">
      <div className="space-y-5">
        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <h1 className="text-2xl font-bold tracking-tight text-foreground">Sự cố &amp; Sửa chữa</h1>
          <Button
            type="button"
            variant="outline"
            size="icon"
            aria-label="Làm mới danh sách sự cố"
            onClick={() => void loadTickets()}
            disabled={loading}
            className="h-11 w-11 self-start sm:self-auto"
          >
            <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
          </Button>
        </div>

        {/* 4 KPI Strip */}
        <div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-primary/10 text-primary shrink-0">
              <Wrench className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs font-medium text-muted-foreground">Tổng phiếu</div>
              <div className="text-xl font-bold text-foreground tabular-nums">{totalCount}</div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-sky-500/10 text-sky-700 shrink-0">
              <AlertCircle className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs font-medium text-muted-foreground">Chờ tiếp nhận</div>
              <div className="text-xl font-bold text-foreground tabular-nums">{newCount}</div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-amber-500/10 text-amber-600 shrink-0">
              <Clock className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs font-medium text-muted-foreground">Đang xử lý</div>
              <div className="text-xl font-bold text-foreground tabular-nums">{inProgressCount}</div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-rose-500/10 text-rose-600 shrink-0">
              <AlertTriangle className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs font-medium text-muted-foreground">Khẩn cấp</div>
              <div className="text-xl font-bold text-rose-600 tabular-nums">{urgentOpenCount}</div>
            </div>
          </div>
        </div>

        {/* Filter Bar */}
        <div className="rounded-xl border border-border bg-card p-3 space-y-3">
          <div className="flex flex-wrap items-center gap-1.5">
            {STATUS_FILTER_OPTIONS.map((option) => {
              const isActive = selectedStatus === option.value;
              return (
                <button
                  key={option.value || "ALL"}
                  type="button"
                  onClick={() => {
                    setSelectedStatus(option.value);
                    setPage(1);
                  }}
                  className={`min-h-[40px] rounded-lg px-3.5 text-xs font-semibold transition-colors ${
                    isActive
                      ? "bg-primary text-primary-foreground"
                      : "bg-muted/60 text-muted-foreground hover:bg-muted hover:text-foreground"
                  }`}
                >
                  {option.label}
                </button>
              );
            })}
          </div>

          <div className="grid grid-cols-1 md:grid-cols-12 gap-2.5">
            <div className="md:col-span-4 relative">
              <Building2 className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
              <select
                aria-label="Lọc theo dãy trọ"
                value={selectedBuildingId}
                onChange={(e) => {
                  setSelectedBuildingId(e.target.value);
                  setPage(1);
                }}
                className="h-10 w-full rounded-md border border-input bg-background pl-9 pr-3 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
              >
                <option value="">Tất cả dãy trọ</option>
                {buildings.map((b) => (
                  <option key={b.id} value={b.id}>
                    {b.name}
                  </option>
                ))}
              </select>
            </div>

            <div className="md:col-span-3">
              <select
                aria-label="Lọc theo mức độ khẩn cấp"
                value={selectedSeverity}
                onChange={(e) => {
                  setSelectedSeverity(e.target.value as TicketSeverityCode | "");
                  setPage(1);
                }}
                className="h-10 w-full rounded-md border border-input bg-background px-3 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
              >
                {SEVERITY_FILTER_OPTIONS.map((opt) => (
                  <option key={opt.value || "ALL"} value={opt.value}>
                    {opt.label}
                  </option>
                ))}
              </select>
            </div>

            <form onSubmit={handleSearchSubmit} className="md:col-span-5 flex items-center gap-2">
              <div className="relative flex-1 min-w-0">
                <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
                <Input
                  value={searchInput}
                  onChange={(e) => setSearchInput(e.target.value)}
                  placeholder="Tìm mã phiếu, phòng, khách thuê..."
                  className="pl-9 h-10"
                />
              </div>
              <Button type="submit" variant="outline" className="h-10 px-3 shrink-0">
                Tìm
              </Button>
            </form>
          </div>
        </div>

        {/* List / Table */}
        {loading ? (
          <div className="rounded-xl border border-border bg-card py-14 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
            <Loader2 className="h-5 w-5 animate-spin text-primary" />
            <span>Đang tải danh sách sự cố...</span>
          </div>
        ) : items.length === 0 ? (
          <div className="rounded-xl border border-dashed border-border bg-card py-14 px-4 flex flex-col items-center justify-center text-center gap-2">
            <div className="flex h-12 w-12 items-center justify-center rounded-full bg-primary/10 text-primary">
              <Wrench className="h-6 w-6" />
            </div>
            <div className="text-base font-semibold text-foreground">Không có phiếu sự cố phù hợp</div>
          </div>
        ) : (
          <>
            {/* Desktop Table */}
            <div className="hidden md:block rounded-xl border border-border bg-card overflow-hidden">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Mã phiếu</TableHead>
                    <TableHead>Phòng &amp; Dãy</TableHead>
                    <TableHead>Sự cố</TableHead>
                    <TableHead>Mức độ</TableHead>
                    <TableHead>Trạng thái</TableHead>
                    <TableHead>Đánh giá</TableHead>
                    <TableHead className="text-right">Thao tác</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {items.map((ticket) => {
                    const statusMeta = getStatusBadgeMeta(ticket.status);
                    const severityMeta = getSeverityBadgeMeta(ticket.severity);

                    return (
                      <TableRow key={ticket.id}>
                        <TableCell className="font-mono text-xs font-semibold text-primary whitespace-nowrap">
                          <div>{ticket.ticketCode}</div>
                          <div className="font-sans text-[11px] font-normal text-muted-foreground tabular-nums mt-0.5">
                            {formatDateTimeVN(ticket.createdAt)}
                          </div>
                        </TableCell>
                        <TableCell className="whitespace-nowrap">
                          <div className="font-semibold text-foreground">Phòng {ticket.roomNumber}</div>
                          <div className="text-xs text-muted-foreground">{ticket.buildingName}</div>
                        </TableCell>
                        <TableCell className="max-w-xs">
                          <div className="font-medium text-foreground truncate">{ticket.title}</div>
                          <div className="flex items-center gap-3 text-xs text-muted-foreground mt-0.5 tabular-nums">
                            <span className="truncate">{ticket.tenantName}</span>
                            {ticket.imageCount > 0 && (
                              <span className="inline-flex items-center gap-1 shrink-0">
                                <Camera className="h-3.5 w-3.5 text-primary" />
                                {ticket.imageCount}
                              </span>
                            )}
                            {ticket.commentCount > 0 && (
                              <span className="inline-flex items-center gap-1 shrink-0">
                                <MessageSquare className="h-3.5 w-3.5" />
                                {ticket.commentCount}
                              </span>
                            )}
                          </div>
                        </TableCell>
                        <TableCell className="whitespace-nowrap">
                          <Badge variant={severityMeta.variant}>{severityMeta.label}</Badge>
                        </TableCell>
                        <TableCell className="whitespace-nowrap">
                          <Badge variant={statusMeta.variant}>{statusMeta.label}</Badge>
                        </TableCell>
                        <TableCell className="whitespace-nowrap tabular-nums">
                          {ticket.rating ? (
                            <span className="inline-flex items-center gap-1 text-xs font-semibold text-amber-600">
                              <Star className="h-3.5 w-3.5 fill-amber-500 text-amber-500" />
                              {ticket.rating}/5
                            </span>
                          ) : (
                            <span className="text-xs text-muted-foreground">—</span>
                          )}
                        </TableCell>
                        <TableCell className="text-right whitespace-nowrap">
                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            onClick={() => void handleOpenDetail(ticket.id)}
                            className="min-h-[38px] gap-1.5"
                          >
                            <Eye className="h-3.5 w-3.5" />
                            Xử lý
                          </Button>
                        </TableCell>
                      </TableRow>
                    );
                  })}
                </TableBody>
              </Table>
            </div>

            {/* Mobile Cards (360px+) */}
            <div className="space-y-3 md:hidden">
              {items.map((ticket) => {
                const statusMeta = getStatusBadgeMeta(ticket.status);
                const severityMeta = getSeverityBadgeMeta(ticket.severity);

                return (
                  <article
                    key={ticket.id}
                    className="rounded-xl border border-border bg-card p-4 space-y-2.5"
                  >
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="font-mono text-xs font-semibold text-primary">
                        {ticket.ticketCode}
                      </span>
                      <div className="flex flex-wrap items-center gap-1.5">
                        <Badge variant={severityMeta.variant}>{severityMeta.label}</Badge>
                        <Badge variant={statusMeta.variant}>{statusMeta.label}</Badge>
                      </div>
                    </div>

                    <h2 className="text-sm font-semibold text-foreground break-words">
                      {ticket.title}
                    </h2>

                    <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-muted-foreground tabular-nums">
                      <span className="font-medium text-foreground">
                        Phòng {ticket.roomNumber} · {ticket.buildingName}
                      </span>
                      <span>{ticket.tenantName}</span>
                      <span>{formatDateTimeVN(ticket.createdAt)}</span>
                      {ticket.imageCount > 0 && (
                        <span className="inline-flex items-center gap-1">
                          <Camera className="h-3.5 w-3.5 text-primary" />
                          {ticket.imageCount}
                        </span>
                      )}
                      {ticket.commentCount > 0 && (
                        <span className="inline-flex items-center gap-1">
                          <MessageSquare className="h-3.5 w-3.5" />
                          {ticket.commentCount}
                        </span>
                      )}
                      {ticket.rating && (
                        <span className="inline-flex items-center gap-1 font-semibold text-amber-600">
                          <Star className="h-3.5 w-3.5 fill-amber-500 text-amber-500" />
                          {ticket.rating}/5
                        </span>
                      )}
                    </div>

                    <Button
                      type="button"
                      variant="outline"
                      onClick={() => void handleOpenDetail(ticket.id)}
                      className="w-full min-h-[44px] gap-1.5"
                    >
                      <Eye className="h-4 w-4" />
                      Chi tiết &amp; Xử lý
                    </Button>
                  </article>
                );
              })}
            </div>

            {/* Pagination */}
            {paged && paged.totalPages > 1 && (
              <div className="flex items-center justify-between pt-2">
                <span className="text-xs text-muted-foreground tabular-nums">
                  Trang {paged.pageNumber} / {paged.totalPages}
                </span>
                <div className="flex items-center gap-2">
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={!paged.hasPreviousPage}
                    onClick={() => setPage((p) => Math.max(1, p - 1))}
                    className="min-h-[40px] gap-1"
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
                    className="min-h-[40px] gap-1"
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

      {/* Dialog Chi tiết & Xử lý Sự cố */}
      <Dialog open={detailOpen} onOpenChange={setDetailOpen}>
        <DialogContent className="sm:max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle className="flex flex-wrap items-center gap-2">
              <span>{selectedDetail ? selectedDetail.ticketCode : "Chi tiết sự cố"}</span>
              {selectedDetail && (
                <Badge variant={getStatusBadgeMeta(selectedDetail.status).variant}>
                  {selectedDetail.statusLabel}
                </Badge>
              )}
            </DialogTitle>
            <DialogDescription className="sr-only">
              Xử lý trạng thái, xem ảnh hiện trường và trao đổi bình luận phiếu sự cố.
            </DialogDescription>
          </DialogHeader>

          {detailLoading ? (
            <div className="py-12 flex items-center justify-center gap-2 text-sm text-muted-foreground">
              <Loader2 className="h-5 w-5 animate-spin text-primary" />
              <span>Đang tải chi tiết...</span>
            </div>
          ) : selectedDetail ? (
            <div className="space-y-5 text-sm">
              {/* Ticket Header Meta */}
              <div className="space-y-2">
                <div className="flex flex-wrap items-center gap-2">
                  <Badge variant={getSeverityBadgeMeta(selectedDetail.severity).variant}>
                    {selectedDetail.severityLabel}
                  </Badge>
                  <span className="text-xs font-medium text-foreground">
                    Phòng {selectedDetail.roomNumber} · {selectedDetail.buildingName}
                  </span>
                </div>
                <h3 className="text-base font-bold text-foreground break-words">
                  {selectedDetail.title}
                </h3>
                <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted-foreground tabular-nums">
                  <span>Khách: {selectedDetail.tenantName}</span>
                  <span className="inline-flex items-center gap-1">
                    <Phone className="h-3.5 w-3.5" />
                    {selectedDetail.tenantPhone}
                  </span>
                  <span>Gửi lúc {formatDateTimeVN(selectedDetail.createdAt)}</span>
                  {selectedDetail.resolvedAt && (
                    <span>Hoàn tất {formatDateTimeVN(selectedDetail.resolvedAt)}</span>
                  )}
                </div>
              </div>

              {/* Action Bar — State Machine */}
              {selectedDetail.status !== "CLOSED" && (() => {
                const resolvedTimestamp = selectedDetail.resolvedAt
                  ? new Date(selectedDetail.resolvedAt).getTime()
                  : null;
                const earliestCloseAt = resolvedTimestamp
                  ? new Date(resolvedTimestamp + 3 * 24 * 60 * 60 * 1000)
                  : null;
                const canStaffClose = earliestCloseAt
                  ? detailLoadedAtMs >= earliestCloseAt.getTime()
                  : false;

                return (
                <div className="rounded-xl border border-border bg-muted/40 p-3 space-y-2">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="text-xs font-semibold text-foreground">Cập nhật tiến độ</span>
                    <div className="flex flex-wrap items-center gap-2">
                      {selectedDetail.status === "NEW" && (
                        <Button
                          type="button"
                          disabled={updatingStatus}
                          onClick={() => void handleTransitionStatus("IN_PROGRESS")}
                          className="min-h-[40px] gap-1.5"
                        >
                          {updatingStatus ? (
                            <Loader2 className="h-4 w-4 animate-spin" />
                          ) : (
                            <Play className="h-4 w-4" />
                          )}
                          Tiếp nhận xử lý
                        </Button>
                      )}

                      {selectedDetail.status === "IN_PROGRESS" && (
                        <Button
                          type="button"
                          disabled={updatingStatus}
                          onClick={() => void handleTransitionStatus("RESOLVED")}
                          className="min-h-[40px] gap-1.5"
                        >
                          {updatingStatus ? (
                            <Loader2 className="h-4 w-4 animate-spin" />
                          ) : (
                            <CheckCircle2 className="h-4 w-4" />
                          )}
                          Đánh dấu đã xử lý
                        </Button>
                      )}

                      {selectedDetail.status === "RESOLVED" && (
                        <>
                          <Button
                            type="button"
                            variant="outline"
                            disabled={updatingStatus}
                            onClick={() => void handleTransitionStatus("IN_PROGRESS")}
                            className="min-h-[40px] gap-1.5"
                          >
                            <RotateCcw className="h-4 w-4" />
                            Mở lại xử lý
                          </Button>
                          <Button
                            type="button"
                            disabled={updatingStatus || !canStaffClose}
                            title={
                              !canStaffClose && earliestCloseAt
                                ? `Chờ khách xác nhận, có thể tự đóng từ ${formatDateTimeVN(earliestCloseAt)}`
                                : "Đóng phiếu sự cố"
                            }
                            onClick={() => void handleTransitionStatus("CLOSED")}
                            className="min-h-[40px] gap-1.5"
                          >
                            {updatingStatus ? (
                              <Loader2 className="h-4 w-4 animate-spin" />
                            ) : (
                              <Lock className="h-4 w-4" />
                            )}
                            Đóng phiếu
                          </Button>
                        </>
                      )}
                    </div>
                  </div>

                  {selectedDetail.status === "RESOLVED" && !canStaffClose && earliestCloseAt && (
                    <div className="text-xs text-amber-800 bg-amber-50 border border-amber-200 rounded-lg px-3 py-2 tabular-nums">
                      Đang chờ khách thuê xác nhận đã xử lý xong. Có thể tự đóng phiếu từ{" "}
                      <span className="font-semibold">{formatDateTimeVN(earliestCloseAt)}</span>.
                    </div>
                  )}
                </div>
                );
              })()}

              {/* Description */}
              <div className="rounded-lg border border-border bg-muted/30 p-3.5 text-foreground whitespace-pre-wrap break-words leading-relaxed">
                {selectedDetail.description}
              </div>

              {/* Images */}
              {selectedDetail.images.length > 0 && (
                <div className="space-y-2">
                  <div className="flex items-center justify-between">
                    <span className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">
                      Ảnh hiện trường
                    </span>
                    <span className="text-xs text-muted-foreground tabular-nums">
                      {selectedDetail.images.length} ảnh
                    </span>
                  </div>
                  <div className="grid grid-cols-3 gap-2.5">
                    {selectedDetail.images.map((img, idx) => (
                      <button
                        key={img.index}
                        type="button"
                        onClick={() => handleOpenImagePreview(selectedDetail, idx)}
                        className="group relative aspect-square rounded-lg border border-border overflow-hidden bg-muted focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                      >
                        {/* eslint-disable-next-line @next/next/no-img-element */}
                        <img
                          src={resolveMediaUrl(img.signedUrl)}
                          alt={`${selectedDetail.ticketCode} ảnh ${img.index}`}
                          className="h-full w-full object-cover transition-transform duration-200 group-hover:scale-105"
                        />
                        <div className="absolute inset-0 bg-black/0 group-hover:bg-black/25 transition-colors flex items-center justify-center">
                          <Eye className="h-5 w-5 text-white opacity-0 group-hover:opacity-100 transition-opacity" />
                        </div>
                      </button>
                    ))}
                  </div>
                </div>
              )}

              {/* Tenant Rating Display */}
              {selectedDetail.rating && (
                <div className="rounded-xl border border-amber-200 bg-amber-50 p-3.5 space-y-1.5">
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-xs font-semibold text-foreground">
                      Đánh giá của khách thuê
                    </span>
                    <div className="flex items-center gap-0.5">
                      {[1, 2, 3, 4, 5].map((star) => (
                        <Star
                          key={star}
                          className={`h-4 w-4 ${
                            star <= (selectedDetail.rating ?? 0)
                              ? "fill-amber-500 text-amber-500"
                              : "text-muted-foreground/35"
                          }`}
                        />
                      ))}
                    </div>
                  </div>
                  {selectedDetail.ratingComment && (
                    <p className="text-xs text-foreground break-words">
                      {selectedDetail.ratingComment}
                    </p>
                  )}
                </div>
              )}

              {/* Comments Thread */}
              <div className="space-y-3 border-t border-border pt-4">
                <div className="flex items-center justify-between">
                  <span className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">
                    Trao đổi tiến độ
                  </span>
                  <span className="text-xs text-muted-foreground tabular-nums">
                    {selectedDetail.comments.length} phản hồi
                  </span>
                </div>

                {selectedDetail.comments.length === 0 ? (
                  <div className="rounded-lg border border-dashed border-border py-5 text-center text-xs text-muted-foreground">
                    Chưa có bình luận nào
                  </div>
                ) : (
                  <div className="space-y-2.5 max-h-64 overflow-y-auto pr-1">
                    {selectedDetail.comments.map((comment) => {
                      const isStaff = comment.authorRole !== "TENANT";
                      return (
                        <div
                          key={comment.id}
                          className={`rounded-lg border p-3 space-y-1 ${
                            isStaff
                              ? "border-primary/25 bg-primary/5"
                              : "border-border bg-muted/35"
                          }`}
                        >
                          <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                            <div className="flex items-center gap-1.5">
                              <span className="font-semibold text-foreground">
                                {comment.authorName}
                              </span>
                              <Badge variant={isStaff ? "info" : "outline"} className="text-[10px] py-0">
                                {getRoleBadgeLabel(comment.authorRole)}
                              </Badge>
                            </div>
                            <span className="text-[11px] text-muted-foreground tabular-nums">
                              {formatDateTimeVN(comment.createdAt)}
                            </span>
                          </div>
                          <p className="text-sm text-foreground whitespace-pre-wrap break-words">
                            {comment.content}
                          </p>
                        </div>
                      );
                    })}
                  </div>
                )}

                {selectedDetail.status !== "CLOSED" ? (
                  <form onSubmit={handleSubmitComment} className="flex flex-col sm:flex-row gap-2">
                    <Input
                      value={commentInput}
                      onChange={(e) => setCommentInput(e.target.value)}
                      maxLength={1000}
                      placeholder="Nhập cập nhật tiến độ hoặc lịch hẹn thợ..."
                      disabled={sendingComment}
                      className="h-11 flex-1"
                    />
                    <Button
                      type="submit"
                      disabled={sendingComment || !commentInput.trim()}
                      className="min-h-[44px] gap-1.5 shrink-0"
                    >
                      {sendingComment ? (
                        <Loader2 className="h-4 w-4 animate-spin" />
                      ) : (
                        <Send className="h-4 w-4" />
                      )}
                      Gửi
                    </Button>
                  </form>
                ) : (
                  <div className="rounded-lg bg-muted/50 px-3 py-2 text-xs text-muted-foreground flex items-center gap-1.5">
                    <Lock className="h-3.5 w-3.5" />
                    <span>Phiếu đã đóng, không thể gửi thêm bình luận.</span>
                  </div>
                )}
              </div>
            </div>
          ) : null}
        </DialogContent>
      </Dialog>

      <FilePreviewModal
        open={previewOpen}
        onOpenChange={setPreviewOpen}
        files={previewFiles}
        initialIndex={previewIndex}
      />
    </AppShell>
  );
}

export default function AdminTicketsPage() {
  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER"]}>
      <AdminTicketsContent />
    </RoleGuard>
  );
}
