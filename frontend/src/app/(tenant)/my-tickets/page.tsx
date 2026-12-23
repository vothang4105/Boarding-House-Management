"use client";

import * as React from "react";
import axios from "axios";
import { toast } from "sonner";
import {
  AlertCircle,
  Camera,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Clock,
  Eye,
  ImagePlus,
  Loader2,
  Lock,
  MessageSquare,
  Plus,
  RefreshCw,
  Search,
  Send,
  Star,
  Trash2,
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
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { resolveMediaUrl, ticketsApi } from "@/lib/api-client";
import { formatDateTimeVN } from "@/lib/formatters";
import type {
  ApiResponse,
  PagedResponse,
  TicketDetail,
  TicketSeverityCode,
  TicketStatusCode,
  TicketSummary,
} from "@/types/api";

const MAX_TICKET_IMAGES = 3;
const MAX_IMAGE_BYTES = 5 * 1024 * 1024;
const ALLOWED_MIME_TYPES = new Set(["image/jpeg", "image/jpg", "image/png", "image/webp"]);

interface SelectedLocalImage {
  id: string;
  file: File;
  previewUrl: string;
}

const STATUS_FILTER_OPTIONS: Array<{ value: TicketStatusCode | ""; label: string }> = [
  { value: "", label: "Tất cả" },
  { value: "NEW", label: "Mới" },
  { value: "IN_PROGRESS", label: "Đang xử lý" },
  { value: "RESOLVED", label: "Đã xử lý" },
  { value: "CLOSED", label: "Đã đóng" },
];

const SEVERITY_OPTIONS: Array<{
  value: TicketSeverityCode;
  label: string;
  activeClass: string;
}> = [
  {
    value: "LOW",
    label: "Thấp",
    activeClass: "border-slate-400 bg-slate-100 text-slate-900 dark:bg-slate-800 dark:text-slate-100",
  },
  {
    value: "MEDIUM",
    label: "Trung bình",
    activeClass: "border-sky-500 bg-sky-50 text-sky-800 dark:bg-sky-950/50 dark:text-sky-200",
  },
  {
    value: "HIGH",
    label: "Cao",
    activeClass: "border-amber-500 bg-amber-50 text-amber-800 dark:bg-amber-950/50 dark:text-amber-200",
  },
  {
    value: "URGENT",
    label: "Khẩn cấp",
    activeClass: "border-rose-500 bg-rose-50 text-rose-700 dark:bg-rose-950/50 dark:text-rose-200",
  },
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

function TenantTicketsContent() {
  const [selectedStatus, setSelectedStatus] = React.useState<TicketStatusCode | "">("");
  const [searchInput, setSearchInput] = React.useState("");
  const [appliedSearch, setAppliedSearch] = React.useState("");
  const [page, setPage] = React.useState(1);

  const [paged, setPaged] = React.useState<PagedResponse<TicketSummary> | null>(null);
  const [loading, setLoading] = React.useState(true);

  // Form tạo phiếu sự cố
  const [createOpen, setCreateOpen] = React.useState(false);
  const [title, setTitle] = React.useState("");
  const [severity, setSeverity] = React.useState<TicketSeverityCode>("MEDIUM");
  const [description, setDescription] = React.useState("");
  const [localImages, setLocalImages] = React.useState<SelectedLocalImage[]>([]);
  const [submitting, setSubmitting] = React.useState(false);
  const fileInputRef = React.useRef<HTMLInputElement | null>(null);

  // Chi tiết phiếu sự cố
  const [detailOpen, setDetailOpen] = React.useState(false);
  const [detailLoading, setDetailLoading] = React.useState(false);
  const [selectedDetail, setSelectedDetail] = React.useState<TicketDetail | null>(null);
  const [closingTicket, setClosingTicket] = React.useState(false);

  // Bình luận & Đánh giá sao
  const [commentInput, setCommentInput] = React.useState("");
  const [sendingComment, setSendingComment] = React.useState(false);
  const [ratingValue, setRatingValue] = React.useState<number>(5);
  const [ratingComment, setRatingComment] = React.useState("");
  const [submittingRating, setSubmittingRating] = React.useState(false);

  // Trình xem ảnh trực tiếp
  const [previewOpen, setPreviewOpen] = React.useState(false);
  const [previewFiles, setPreviewFiles] = React.useState<PreviewFileItem[]>([]);
  const [previewIndex, setPreviewIndex] = React.useState(0);

  const localImagesRef = React.useRef<SelectedLocalImage[]>([]);
  localImagesRef.current = localImages;

  React.useEffect(() => {
    return () => {
      for (const item of localImagesRef.current) {
        URL.revokeObjectURL(item.previewUrl);
      }
    };
  }, []);

  // Tự mở form tạo mới khi đi từ nút "Gửi yêu cầu mới" trên /portal
  React.useEffect(() => {
    if (typeof window === "undefined") return;
    const params = new URLSearchParams(window.location.search);
    if (params.get("new") === "1") {
      setCreateOpen(true);
    }
  }, []);

  const loadTickets = React.useCallback(async () => {
    setLoading(true);
    try {
      const res = await ticketsApi.list({
        status: selectedStatus || undefined,
        search: appliedSearch || undefined,
        page,
        pageSize: 12,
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
  }, [selectedStatus, appliedSearch, page]);

  React.useEffect(() => {
    void loadTickets();
  }, [loadTickets]);

  const resetCreateForm = React.useCallback(() => {
    setTitle("");
    setSeverity("MEDIUM");
    setDescription("");
    setLocalImages((prev) => {
      for (const item of prev) {
        URL.revokeObjectURL(item.previewUrl);
      }
      return [];
    });
    if (fileInputRef.current) {
      fileInputRef.current.value = "";
    }
  }, []);

  const handleFileChange = (event: React.ChangeEvent<HTMLInputElement>) => {
    const picked = Array.from(event.target.files ?? []);
    if (picked.length === 0) return;

    const remaining = MAX_TICKET_IMAGES - localImages.length;
    if (picked.length > remaining) {
      toast.error(`Chỉ được đính kèm tối đa ${MAX_TICKET_IMAGES} ảnh cho mỗi phiếu.`);
    }

    const accepted: SelectedLocalImage[] = [];
    for (const file of picked.slice(0, Math.max(0, remaining))) {
      if (!ALLOWED_MIME_TYPES.has(file.type.toLowerCase())) {
        toast.error(`Tệp "${file.name}" không đúng định dạng ảnh JPG, PNG hoặc WEBP.`);
        continue;
      }
      if (file.size > MAX_IMAGE_BYTES) {
        toast.error(`Ảnh "${file.name}" vượt quá dung lượng 5MB.`);
        continue;
      }
      accepted.push({
        id: `${file.name}-${file.size}-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`,
        file,
        previewUrl: URL.createObjectURL(file),
      });
    }

    if (accepted.length > 0) {
      setLocalImages((prev) => [...prev, ...accepted]);
    }
    event.target.value = "";
  };

  const handleRemoveLocalImage = (id: string) => {
    setLocalImages((prev) => {
      const target = prev.find((item) => item.id === id);
      if (target) {
        URL.revokeObjectURL(target.previewUrl);
      }
      return prev.filter((item) => item.id !== id);
    });
  };

  const handleOpenLocalPreview = (index: number) => {
    const items: PreviewFileItem[] = localImages.map((img, idx) => ({
      id: img.id,
      url: img.previewUrl,
      title: `Ảnh đính kèm ${idx + 1}`,
      type: "image",
    }));
    setPreviewFiles(items);
    setPreviewIndex(index);
    setPreviewOpen(true);
  };

  const handleCreateSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    const trimmedTitle = title.trim();
    const trimmedDescription = description.trim();

    if (!trimmedTitle) {
      toast.error("Vui lòng nhập tiêu đề sự cố.");
      return;
    }
    if (!trimmedDescription) {
      toast.error("Vui lòng nhập mô tả chi tiết sự cố.");
      return;
    }
    if (localImages.length > MAX_TICKET_IMAGES) {
      toast.error(`Chỉ được đính kèm tối đa ${MAX_TICKET_IMAGES} ảnh.`);
      return;
    }

    setSubmitting(true);
    try {
      const res = await ticketsApi.create({
        title: trimmedTitle,
        description: trimmedDescription,
        severity,
        images: localImages.map((item) => item.file),
      });
      if (res.success && res.data) {
        toast.success(res.message || `Đã gửi phiếu ${res.data.ticketCode}.`);
        resetCreateForm();
        setCreateOpen(false);
        setSelectedStatus("");
        setPage(1);
        await loadTickets();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể gửi phiếu sự cố.");
      } else {
        toast.error("Không thể gửi phiếu sự cố.");
      }
    } finally {
      setSubmitting(false);
    }
  };

  const handleOpenDetail = async (ticketId: string) => {
    setDetailOpen(true);
    setDetailLoading(true);
    setSelectedDetail(null);
    setCommentInput("");
    setRatingValue(5);
    setRatingComment("");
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

  const handleConfirmCloseTicket = async () => {
    if (!selectedDetail) return;
    setClosingTicket(true);
    try {
      const res = await ticketsApi.updateStatus(selectedDetail.id, { status: "CLOSED" });
      if (res.success && res.data) {
        setSelectedDetail(res.data);
        toast.success(res.message || "Đã xác nhận và đóng phiếu sự cố.");
        await loadTickets();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể đóng phiếu sự cố.");
      } else {
        toast.error("Không thể đóng phiếu sự cố.");
      }
    } finally {
      setClosingTicket(false);
    }
  };

  const handleSubmitComment = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!selectedDetail) return;
    const trimmed = commentInput.trim();
    if (!trimmed) {
      toast.error("Vui lòng nhập nội dung bình luận.");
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

  const handleSubmitRating = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!selectedDetail) return;

    setSubmittingRating(true);
    try {
      const res = await ticketsApi.rate(selectedDetail.id, {
        rating: ratingValue,
        ratingComment: ratingComment.trim() || null,
      });
      if (res.success && res.data) {
        setSelectedDetail(res.data);
        toast.success(res.message || "Cảm ơn bạn đã gửi đánh giá.");
        await loadTickets();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể gửi đánh giá.");
      } else {
        toast.error("Không thể gửi đánh giá.");
      }
    } finally {
      setSubmittingRating(false);
    }
  };

  const handleOpenDetailImagePreview = (detail: TicketDetail, index: number) => {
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

  const items = paged?.items ?? [];
  const totalCount = paged?.totalCount ?? 0;
  const openCount = React.useMemo(
    () => items.filter((item) => item.status === "NEW" || item.status === "IN_PROGRESS").length,
    [items]
  );
  const resolvedCount = React.useMemo(
    () => items.filter((item) => item.status === "RESOLVED" || item.status === "CLOSED").length,
    [items]
  );

  return (
    <AppShell title="Sự cố của tôi">
      <div className="space-y-5">
        {/* Top Action Bar */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <h1 className="text-2xl font-bold tracking-tight text-foreground">Sự cố của tôi</h1>
          <div className="flex items-center gap-2">
            <Button
              type="button"
              onClick={() => setCreateOpen(true)}
              className="min-h-[44px] gap-2 flex-1 sm:flex-initial"
            >
              <Plus className="h-4 w-4" />
              Báo cáo sự cố
            </Button>
            <Button
              type="button"
              variant="outline"
              size="icon"
              aria-label="Làm mới danh sách sự cố"
              onClick={() => void loadTickets()}
              disabled={loading}
              className="h-11 w-11 shrink-0"
            >
              <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
            </Button>
          </div>
        </div>

        {/* Summary Strip */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-primary/10 text-primary shrink-0">
              <Wrench className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs font-medium text-muted-foreground">Tổng yêu cầu</div>
              <div className="text-xl font-bold text-foreground tabular-nums">{totalCount}</div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-amber-500/10 text-amber-600 shrink-0">
              <Clock className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs font-medium text-muted-foreground">Đang chờ &amp; xử lý</div>
              <div className="text-xl font-bold text-foreground tabular-nums">{openCount}</div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-emerald-500/10 text-emerald-600 shrink-0">
              <CheckCircle2 className="h-5 w-5" />
            </div>
            <div className="min-w-0">
              <div className="text-xs font-medium text-muted-foreground">Đã khắc phục</div>
              <div className="text-xl font-bold text-foreground tabular-nums">{resolvedCount}</div>
            </div>
          </div>
        </div>

        {/* Filters & Search */}
        <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3 rounded-xl border border-border bg-card p-3">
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

          <form onSubmit={handleSearchSubmit} className="flex items-center gap-2 w-full lg:w-80">
            <div className="relative flex-1 min-w-0">
              <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
              <Input
                value={searchInput}
                onChange={(e) => setSearchInput(e.target.value)}
                placeholder="Tìm mã phiếu, tiêu đề..."
                className="pl-9 h-10"
              />
            </div>
            <Button type="submit" variant="outline" className="h-10 px-3 shrink-0">
              Tìm
            </Button>
          </form>
        </div>

        {/* Ticket List */}
        {loading ? (
          <div className="rounded-xl border border-border bg-card py-14 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
            <Loader2 className="h-5 w-5 animate-spin text-primary" />
            <span>Đang tải danh sách sự cố...</span>
          </div>
        ) : items.length === 0 ? (
          <div className="rounded-xl border border-dashed border-border bg-card py-14 px-4 flex flex-col items-center justify-center text-center gap-3">
            <div className="flex h-12 w-12 items-center justify-center rounded-full bg-primary/10 text-primary">
              <Wrench className="h-6 w-6" />
            </div>
            <div className="text-base font-semibold text-foreground">Chưa có phiếu sự cố nào</div>
            <Button type="button" onClick={() => setCreateOpen(true)} className="min-h-[44px] gap-2">
              <Plus className="h-4 w-4" />
              Báo cáo sự cố
            </Button>
          </div>
        ) : (
          <div className="space-y-3">
            {items.map((ticket) => {
              const statusMeta = getStatusBadgeMeta(ticket.status);
              const severityMeta = getSeverityBadgeMeta(ticket.severity);

              return (
                <article
                  key={ticket.id}
                  className="rounded-xl border border-border bg-card p-4 transition-colors hover:border-primary/40"
                >
                  <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-3">
                    <div className="min-w-0 space-y-2 flex-1">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="font-mono text-xs font-semibold text-primary">
                          {ticket.ticketCode}
                        </span>
                        <Badge variant={statusMeta.variant}>{statusMeta.label}</Badge>
                        <Badge variant={severityMeta.variant}>{severityMeta.label}</Badge>
                      </div>

                      <h2 className="text-base font-semibold text-foreground break-words">
                        {ticket.title}
                      </h2>

                      <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted-foreground tabular-nums">
                        <span>
                          Phòng {ticket.roomNumber} · {ticket.buildingName}
                        </span>
                        <span>Gửi lúc {formatDateTimeVN(ticket.createdAt)}</span>
                        {ticket.imageCount > 0 && (
                          <span className="inline-flex items-center gap-1 font-medium text-foreground">
                            <Camera className="h-3.5 w-3.5 text-primary" />
                            {ticket.imageCount} ảnh
                          </span>
                        )}
                        {ticket.commentCount > 0 && (
                          <span className="inline-flex items-center gap-1 font-medium text-foreground">
                            <MessageSquare className="h-3.5 w-3.5" />
                            {ticket.commentCount} phản hồi
                          </span>
                        )}
                        {ticket.rating && (
                          <span className="inline-flex items-center gap-1 font-semibold text-amber-600">
                            <Star className="h-3.5 w-3.5 fill-amber-500 text-amber-500" />
                            {ticket.rating}/5
                          </span>
                        )}
                      </div>
                    </div>

                    <div className="flex items-center gap-2 shrink-0">
                      <Button
                        type="button"
                        variant="outline"
                        onClick={() => void handleOpenDetail(ticket.id)}
                        className="min-h-[42px] w-full sm:w-auto gap-1.5"
                      >
                        <Eye className="h-4 w-4" />
                        Chi tiết
                      </Button>
                    </div>
                  </div>
                </article>
              );
            })}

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
          </div>
        )}
      </div>

      {/* Dialog Báo cáo sự cố mới */}
      <Dialog
        open={createOpen}
        onOpenChange={(open) => {
          if (!submitting) {
            setCreateOpen(open);
          }
        }}
      >
        <DialogContent className="sm:max-w-lg max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>Báo cáo sự cố mới</DialogTitle>
            <DialogDescription className="sr-only">
              Biểu mẫu gửi yêu cầu sửa chữa sự cố kèm tối đa 3 ảnh hiện trường.
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleCreateSubmit} className="space-y-4">
            <div className="space-y-1.5">
              <label htmlFor="ticket-title" className="text-sm font-medium text-foreground">
                Tiêu đề sự cố
              </label>
              <Input
                id="ticket-title"
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                maxLength={200}
                placeholder="Rò rỉ nước bồn rửa mặt, hỏng đèn..."
                required
                className="h-11"
              />
            </div>

            <div className="space-y-1.5">
              <span className="text-sm font-medium text-foreground block">Mức độ khẩn cấp</span>
              <div className="grid grid-cols-2 sm:grid-cols-4 gap-2">
                {SEVERITY_OPTIONS.map((opt) => {
                  const isSelected = severity === opt.value;
                  return (
                    <button
                      key={opt.value}
                      type="button"
                      onClick={() => setSeverity(opt.value)}
                      className={`min-h-[42px] rounded-lg border px-3 text-xs font-semibold transition-colors ${
                        isSelected
                          ? opt.activeClass
                          : "border-border bg-background text-muted-foreground hover:bg-muted hover:text-foreground"
                      }`}
                    >
                      {opt.label}
                    </button>
                  );
                })}
              </div>
            </div>

            <div className="space-y-1.5">
              <label htmlFor="ticket-description" className="text-sm font-medium text-foreground">
                Mô tả chi tiết
              </label>
              <textarea
                id="ticket-description"
                rows={4}
                value={description}
                onChange={(e) => setDescription(e.target.value)}
                maxLength={2000}
                required
                placeholder="Mô tả tình trạng hư hỏng và khung giờ có mặt ở phòng..."
                className="w-full rounded-md border border-input bg-background px-3 py-2.5 text-sm text-foreground placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
              />
            </div>

            {/* Image Upload (Max 3) */}
            <div className="space-y-2">
              <div className="flex items-center justify-between gap-2">
                <span className="text-sm font-medium text-foreground">Ảnh hiện trường</span>
                <span className="text-xs font-medium text-muted-foreground tabular-nums">
                  {localImages.length} / {MAX_TICKET_IMAGES}
                </span>
              </div>

              <input
                ref={fileInputRef}
                type="file"
                accept="image/jpeg,image/png,image/webp"
                multiple
                onChange={handleFileChange}
                className="hidden"
              />

              <div className="grid grid-cols-3 gap-2.5">
                {localImages.map((img, idx) => (
                  <div
                    key={img.id}
                    className="group relative aspect-square rounded-lg border border-border overflow-hidden bg-muted"
                  >
                    <button
                      type="button"
                      onClick={() => handleOpenLocalPreview(idx)}
                      className="h-full w-full block focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                      aria-label={`Xem ảnh ${idx + 1}`}
                    >
                      {/* eslint-disable-next-line @next/next/no-img-element */}
                      <img
                        src={img.previewUrl}
                        alt={`Ảnh hiện trường ${idx + 1}`}
                        className="h-full w-full object-cover"
                      />
                    </button>
                    <button
                      type="button"
                      aria-label={`Xóa ảnh ${idx + 1}`}
                      onClick={() => handleRemoveLocalImage(img.id)}
                      className="absolute top-1.5 right-1.5 flex h-8 w-8 items-center justify-center rounded-full bg-black/65 text-white hover:bg-rose-600 transition-colors"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                  </div>
                ))}

                {localImages.length < MAX_TICKET_IMAGES && (
                  <button
                    type="button"
                    onClick={() => fileInputRef.current?.click()}
                    className="aspect-square rounded-lg border border-dashed border-border bg-muted/40 hover:bg-muted/80 hover:border-primary/50 flex flex-col items-center justify-center gap-1.5 text-xs font-medium text-muted-foreground hover:text-foreground transition-colors min-h-[88px]"
                  >
                    <ImagePlus className="h-5 w-5 text-primary" />
                    <span>Thêm ảnh</span>
                  </button>
                )}
              </div>
            </div>

            <DialogFooter className="gap-2 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setCreateOpen(false)}
                disabled={submitting}
                className="min-h-[44px]"
              >
                Hủy
              </Button>
              <Button type="submit" disabled={submitting} className="min-h-[44px] gap-2">
                {submitting && <Loader2 className="h-4 w-4 animate-spin" />}
                Gửi yêu cầu
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* Dialog Chi tiết phiếu sự cố */}
      <Dialog open={detailOpen} onOpenChange={setDetailOpen}>
        <DialogContent className="sm:max-w-xl max-h-[90vh] overflow-y-auto">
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
              Thông tin chi tiết phiếu báo cáo sự cố và ảnh đính kèm.
            </DialogDescription>
          </DialogHeader>

          {detailLoading ? (
            <div className="py-12 flex items-center justify-center gap-2 text-sm text-muted-foreground">
              <Loader2 className="h-5 w-5 animate-spin text-primary" />
              <span>Đang tải chi tiết...</span>
            </div>
          ) : selectedDetail ? (
            <div className="space-y-4 text-sm">
              <div className="space-y-1.5">
                <div className="flex flex-wrap items-center gap-2">
                  <Badge variant={getSeverityBadgeMeta(selectedDetail.severity).variant}>
                    {selectedDetail.severityLabel}
                  </Badge>
                  <span className="text-xs text-muted-foreground tabular-nums">
                    Phòng {selectedDetail.roomNumber} · {selectedDetail.buildingName}
                  </span>
                </div>
                <h3 className="text-base font-bold text-foreground break-words">
                  {selectedDetail.title}
                </h3>
              </div>

              <div className="rounded-lg border border-border bg-muted/35 p-3.5 text-foreground whitespace-pre-wrap break-words leading-relaxed">
                {selectedDetail.description}
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2 text-xs tabular-nums">
                <div className="rounded-lg border border-border px-3 py-2 flex justify-between gap-2">
                  <span className="text-muted-foreground">Ngày gửi</span>
                  <span className="font-medium text-foreground">
                    {formatDateTimeVN(selectedDetail.createdAt)}
                  </span>
                </div>
                <div className="rounded-lg border border-border px-3 py-2 flex justify-between gap-2">
                  <span className="text-muted-foreground">Cập nhật</span>
                  <span className="font-medium text-foreground">
                    {formatDateTimeVN(selectedDetail.updatedAt)}
                  </span>
                </div>
              </div>

              {/* Ảnh hiện trường xem trực tiếp qua FilePreviewModal */}
              <div className="space-y-2">
                <div className="flex items-center justify-between">
                  <span className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">
                    Ảnh đính kèm
                  </span>
                  <span className="text-xs text-muted-foreground tabular-nums">
                    {selectedDetail.images.length} ảnh
                  </span>
                </div>

                {selectedDetail.images.length > 0 ? (
                  <div className="grid grid-cols-3 gap-2.5">
                    {selectedDetail.images.map((img, idx) => (
                      <button
                        key={img.index}
                        type="button"
                        onClick={() => handleOpenDetailImagePreview(selectedDetail, idx)}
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
                ) : (
                  <div className="rounded-lg border border-dashed border-border py-5 text-center text-xs text-muted-foreground flex items-center justify-center gap-1.5">
                    <AlertCircle className="h-4 w-4" />
                    <span>Không có ảnh đính kèm</span>
                  </div>
                )}
              </div>

              {/* Xác nhận nghiệm thu & Đóng phiếu khi Đã xử lý */}
              {selectedDetail.status === "RESOLVED" && (
                <div className="rounded-xl border border-emerald-200 bg-emerald-50/70 dark:border-emerald-900 dark:bg-emerald-950/25 p-3.5 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                  <div className="text-xs font-medium text-foreground">
                    Sự cố đã được khắc phục. Xác nhận đóng phiếu để đánh giá chất lượng xử lý.
                  </div>
                  <Button
                    type="button"
                    disabled={closingTicket}
                    onClick={() => void handleConfirmCloseTicket()}
                    className="min-h-[42px] gap-1.5 shrink-0"
                  >
                    {closingTicket ? (
                      <Loader2 className="h-4 w-4 animate-spin" />
                    ) : (
                      <CheckCircle2 className="h-4 w-4" />
                    )}
                    Xác nhận &amp; Đóng phiếu
                  </Button>
                </div>
              )}

              {/* Đánh giá 1–5 sao khi phiếu đã đóng */}
              {selectedDetail.status === "CLOSED" && (
                <div className="rounded-xl border border-amber-200 bg-amber-50/60 dark:border-amber-900 dark:bg-amber-950/25 p-4 space-y-3">
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-xs font-semibold uppercase tracking-wide text-foreground">
                      Đánh giá chất lượng xử lý
                    </span>
                    {selectedDetail.rating && (
                      <span className="text-xs font-bold text-amber-600 tabular-nums">
                        {selectedDetail.rating}/5 sao
                      </span>
                    )}
                  </div>

                  {selectedDetail.rating ? (
                    <div className="space-y-1.5">
                      <div className="flex items-center gap-1">
                        {[1, 2, 3, 4, 5].map((star) => (
                          <Star
                            key={star}
                            className={`h-5 w-5 ${
                              star <= (selectedDetail.rating ?? 0)
                                ? "fill-amber-500 text-amber-500"
                                : "text-muted-foreground/35"
                            }`}
                          />
                        ))}
                      </div>
                      {selectedDetail.ratingComment && (
                        <p className="text-xs text-foreground break-words">
                          {selectedDetail.ratingComment}
                        </p>
                      )}
                    </div>
                  ) : (
                    <form onSubmit={handleSubmitRating} className="space-y-3">
                      <div className="flex items-center gap-1.5">
                        {[1, 2, 3, 4, 5].map((star) => (
                          <button
                            key={star}
                            type="button"
                            aria-label={`Chấm ${star} sao`}
                            onClick={() => setRatingValue(star)}
                            className="flex h-10 w-10 items-center justify-center rounded-lg hover:bg-amber-500/15 transition-colors"
                          >
                            <Star
                              className={`h-6 w-6 ${
                                star <= ratingValue
                                  ? "fill-amber-500 text-amber-500"
                                  : "text-muted-foreground/45"
                              }`}
                            />
                          </button>
                        ))}
                      </div>

                      <textarea
                        rows={2}
                        value={ratingComment}
                        onChange={(e) => setRatingComment(e.target.value)}
                        maxLength={1000}
                        placeholder="Chia sẻ nhận xét về tốc độ và chất lượng sửa chữa..."
                        className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm text-foreground placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                      />

                      <Button
                        type="submit"
                        disabled={submittingRating}
                        className="min-h-[42px] gap-1.5"
                      >
                        {submittingRating ? (
                          <Loader2 className="h-4 w-4 animate-spin" />
                        ) : (
                          <Star className="h-4 w-4" />
                        )}
                        Gửi đánh giá
                      </Button>
                    </form>
                  )}
                </div>
              )}

              {/* Luồng bình luận hai chiều */}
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
                  <div className="space-y-2.5 max-h-60 overflow-y-auto pr-1">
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
                                {comment.authorRole === "OWNER"
                                  ? "Chủ trọ"
                                  : comment.authorRole === "MANAGER"
                                    ? "Quản lý"
                                    : "Bạn"}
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
                      placeholder="Nhập phản hồi cho quản lý..."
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

export default function TenantMyTicketsPage() {
  return (
    <RoleGuard allowedRoles={["TENANT"]}>
      <TenantTicketsContent />
    </RoleGuard>
  );
}
