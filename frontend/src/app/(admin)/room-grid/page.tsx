"use client";

import * as React from "react";
import Link from "next/link";
import axios from "axios";
import { toast } from "sonner";
import {
  ArrowRight,
  Image as ImageIcon,
  Loader2,
  Plus,
  RefreshCw,
  Search,
  Star,
  Trash2,
  Upload,
  Users,
} from "lucide-react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import {
  FilePreviewModal,
  type PreviewFileItem,
} from "@/components/common/FilePreviewModal";
import { Button } from "@/components/ui/button";
import { Badge } from "@/components/ui/badge";
import { Input } from "@/components/ui/input";
import {
  Sheet,
  SheetContent,
  SheetHeader,
  SheetTitle,
  SheetDescription,
} from "@/components/ui/sheet";
import { resolveMediaUrl, roomsApi } from "@/lib/api-client";
import { formatVND } from "@/lib/formatters";
import type {
  ApiResponse,
  RoomDetailItem,
  RoomGridCell,
  RoomGridResponse,
  RoomStatusCode,
} from "@/types/api";

const MAX_ROOM_IMAGES = 5;
const MAX_IMAGE_BYTES = 5 * 1024 * 1024;
const ALLOWED_MIME_TYPES = ["image/jpeg", "image/jpg", "image/png", "image/webp"];

function getStatusVisual(status: RoomStatusCode) {
  switch (status) {
    case "EMPTY":
      return {
        accentBar: "bg-emerald-500",
        dot: "bg-emerald-500",
        badgeVariant: "success" as const,
        label: "Trống",
      };
    case "OCCUPIED":
      return {
        accentBar: "bg-sky-600",
        dot: "bg-sky-600",
        badgeVariant: "info" as const,
        label: "Đang thuê",
      };
    case "DEPOSITED":
      return {
        accentBar: "bg-amber-500",
        dot: "bg-amber-500",
        badgeVariant: "warning" as const,
        label: "Đặt cọc",
      };
    case "MAINTENANCE":
      return {
        accentBar: "bg-rose-600",
        dot: "bg-rose-600",
        badgeVariant: "destructive" as const,
        label: "Bảo trì",
      };
  }
}

interface RoomInspectorBodyProps {
  room: RoomDetailItem | null;
  loading: boolean;
  uploading: boolean;
  onUploadFiles: (files: File[]) => void;
  onSetPrimary: (imageId: string) => void;
  onDeleteImage: (imageId: string) => void;
  onOpenPreview: (index: number) => void;
}

function RoomInspectorBody({
  room,
  loading,
  uploading,
  onUploadFiles,
  onSetPrimary,
  onDeleteImage,
  onOpenPreview,
}: RoomInspectorBodyProps) {
  const fileInputRef = React.useRef<HTMLInputElement | null>(null);

  if (loading) {
    return (
      <div className="py-16 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
        <Loader2 className="h-5 w-5 animate-spin text-primary" />
        Đang tải thông tin phòng...
      </div>
    );
  }

  if (!room) {
    return (
      <div className="py-16 text-center space-y-2 px-4">
        <p className="text-sm font-semibold text-foreground">Chọn một phòng để xem chi tiết</p>
        <p className="text-xs text-muted-foreground">
          Nhấn vào bất kỳ ô phòng nào trên sơ đồ để xem giá thuê, ảnh phòng và hợp đồng hiện tại.
        </p>
      </div>
    );
  }

  const statusVisual = getStatusVisual(room.status);
  const remainingSlots = Math.max(0, MAX_ROOM_IMAGES - room.images.length);

  const handleFileChange = (event: React.ChangeEvent<HTMLInputElement>) => {
    const selected = Array.from(event.target.files ?? []);
    event.target.value = "";
    if (selected.length === 0) return;

    if (selected.length > remainingSlots) {
      toast.error(`Phòng chỉ còn tối đa ${remainingSlots} vị trí ảnh (giới hạn ${MAX_ROOM_IMAGES} ảnh/phòng).`);
      return;
    }

    for (const file of selected) {
      if (!ALLOWED_MIME_TYPES.includes(file.type)) {
        toast.error(`Tệp "${file.name}" không hợp lệ. Chỉ chấp nhận JPG, PNG hoặc WEBP.`);
        return;
      }
      if (file.size > MAX_IMAGE_BYTES) {
        toast.error(`Ảnh "${file.name}" vượt quá giới hạn tối đa 5MB.`);
        return;
      }
    }

    onUploadFiles(selected);
  };

  return (
    <div className="space-y-5">
      {/* Header phòng */}
      <div className="flex items-start justify-between gap-2">
        <div className="min-w-0">
          <div className="flex items-center gap-2 flex-wrap">
            <h2 className="text-xl font-bold text-foreground">Phòng {room.roomNumber}</h2>
            <Badge variant={statusVisual.badgeVariant}>{room.statusLabel}</Badge>
          </div>
          <p className="text-xs text-muted-foreground mt-1">
            {room.buildingName} · {room.roomTypeLabel} (tối đa {room.maxOccupants} người)
          </p>
        </div>
        <Link href={`/manage-rooms?buildingId=${room.buildingId}`}>
          <Button variant="outline" size="sm" className="min-h-[38px] text-xs">
            Sửa phòng
          </Button>
        </Link>
      </div>

      {/* Thẻ giá thuê Trust Teal khớp 03_room_grid.png */}
      <div
        className="rounded-xl p-4 text-white space-y-3"
        style={{ backgroundColor: "var(--sidebar)" }}
      >
        <div className="flex items-center justify-between gap-2 text-xs">
          <button
            type="button"
            disabled={room.images.length === 0}
            onClick={() => onOpenPreview(0)}
            className="inline-flex items-center gap-1.5 rounded-lg bg-white/12 px-2.5 py-1 font-medium text-teal-100 hover:bg-white/20 disabled:opacity-50 transition-colors"
          >
            <ImageIcon className="h-3.5 w-3.5" />
            <span>{room.images.length} ảnh phòng</span>
          </button>
          <span className="text-teal-200/90 tabular-nums">
            {room.areaSquareMeters} m&sup2;
          </span>
        </div>

        <div className="flex items-end justify-between gap-2">
          <div>
            <div className="text-[11px] text-teal-200/80">Giá thuê niêm yết</div>
            <div className="text-2xl font-bold tabular-nums tracking-tight">
              {formatVND(room.basePrice)}
              <span className="text-xs font-normal text-teal-200/80">/tháng</span>
            </div>
          </div>
          <span className="rounded-lg bg-primary px-2.5 py-1 text-[11px] font-semibold text-white">
            Đặt cọc 1 tháng
          </span>
        </div>
      </div>

      {/* Thư viện ảnh phòng (tối đa 5 ảnh - FR-06 + NOTE-06) */}
      <div className="space-y-2.5">
        <div className="flex items-center justify-between gap-2">
          <span className="text-xs font-semibold uppercase tracking-wider text-muted-foreground">
            Thư viện ảnh ({room.images.length}/{MAX_ROOM_IMAGES})
          </span>
          <div>
            <input
              ref={fileInputRef}
              type="file"
              accept="image/jpeg,image/png,image/webp"
              multiple
              onChange={handleFileChange}
              className="hidden"
            />
            <Button
              type="button"
              variant="outline"
              size="sm"
              disabled={uploading || remainingSlots === 0}
              onClick={() => fileInputRef.current?.click()}
              className="min-h-[36px] gap-1.5 text-xs"
            >
              {uploading ? (
                <Loader2 className="h-3.5 w-3.5 animate-spin" />
              ) : (
                <Upload className="h-3.5 w-3.5" />
              )}
              <span>{remainingSlots === 0 ? "Đã đủ 5 ảnh" : "Tải ảnh lên"}</span>
            </Button>
          </div>
        </div>

        {room.images.length === 0 ? (
          <button
            type="button"
            disabled={uploading}
            onClick={() => fileInputRef.current?.click()}
            className="w-full rounded-xl border border-dashed border-border bg-muted/30 px-4 py-6 text-center hover:border-primary/50 hover:bg-accent/40 transition-colors"
          >
            <ImageIcon className="h-6 w-6 mx-auto text-muted-foreground mb-1.5" />
            <p className="text-xs font-medium text-foreground">Chưa có ảnh phòng</p>
            <p className="text-[11px] text-muted-foreground mt-0.5">
              Tải lên tối đa 5 ảnh (JPG, PNG, WEBP &le; 5MB/ảnh)
            </p>
          </button>
        ) : (
          <div className="grid grid-cols-3 gap-2">
            {room.images.map((img, index) => {
              const resolvedUrl = resolveMediaUrl(img.imageUrl);
              return (
                <div
                  key={img.id}
                  className="group relative aspect-[4/3] rounded-lg overflow-hidden border border-border bg-muted"
                >
                  <button
                    type="button"
                    onClick={() => onOpenPreview(index)}
                    className="h-full w-full block focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                  >
                    {/* eslint-disable-next-line @next/next/no-img-element */}
                    <img
                      src={resolvedUrl}
                      alt={`Phòng ${room.roomNumber} - ảnh ${index + 1}`}
                      className="h-full w-full object-cover transition-transform duration-200 group-hover:scale-105"
                    />
                  </button>

                  {img.isPrimary && (
                    <span className="absolute left-1.5 top-1.5 rounded bg-primary/90 px-1.5 py-0.5 text-[10px] font-semibold text-white">
                      Chính
                    </span>
                  )}

                  <div className="absolute right-1 top-1 flex items-center gap-1 opacity-100 sm:opacity-0 sm:group-hover:opacity-100 transition-opacity">
                    {!img.isPrimary && (
                      <button
                        type="button"
                        aria-label="Đặt làm ảnh đại diện"
                        onClick={() => onSetPrimary(img.id)}
                        className="flex h-7 w-7 items-center justify-center rounded-md bg-black/65 text-amber-300 hover:bg-black/85"
                      >
                        <Star className="h-3.5 w-3.5" />
                      </button>
                    )}
                    <button
                      type="button"
                      aria-label="Xóa ảnh phòng"
                      onClick={() => onDeleteImage(img.id)}
                      className="flex h-7 w-7 items-center justify-center rounded-md bg-black/65 text-rose-300 hover:bg-rose-700 hover:text-white"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </div>

      {/* Bảng đơn giá dịch vụ cố định khớp 03_room_grid.png */}
      <div className="space-y-2">
        <div className="text-xs font-semibold uppercase tracking-wider text-muted-foreground">
          Bảng giá dịch vụ cố định
        </div>
        <div className="rounded-xl border border-border divide-y divide-border text-xs bg-background/50">
          <div className="flex items-center justify-between px-3.5 py-2.5">
            <span className="text-muted-foreground">Điện sinh hoạt</span>
            <span className="font-semibold text-foreground tabular-nums">3.500₫ / kWh</span>
          </div>
          <div className="flex items-center justify-between px-3.5 py-2.5">
            <span className="text-muted-foreground">Nước sinh hoạt</span>
            <span className="font-semibold text-foreground tabular-nums">100.000₫ / người</span>
          </div>
          <div className="flex items-center justify-between px-3.5 py-2.5">
            <span className="text-muted-foreground">Internet Wi-Fi cáp quang</span>
            <span className="font-semibold text-foreground tabular-nums">50.000₫ / người</span>
          </div>
          <div className="flex items-center justify-between px-3.5 py-2.5">
            <span className="text-muted-foreground">Rác vệ sinh · Giữ xe máy</span>
            <span className="font-semibold text-foreground tabular-nums">20k/phòng · 100k/xe</span>
          </div>
        </div>
      </div>

      {/* Hợp đồng hiện tại (nếu đang thuê) */}
      {room.activeContract && (
        <div className="rounded-xl border border-sky-200 bg-sky-50/70 p-3.5 space-y-1.5 text-xs">
          <div className="flex items-center justify-between">
            <span className="font-semibold text-sky-900">Hợp đồng đang hiệu lực</span>
            <Badge variant="info">{room.activeContract.contractCode}</Badge>
          </div>
          <div className="text-sky-900/90">
            Đại diện: <strong>{room.activeContract.representativeName}</strong> ({room.activeContract.currentOccupants}/{room.maxOccupants} người)
          </div>
          <div className="text-sky-800/80 tabular-nums">
            Hiệu lực: {room.activeContract.startDate} &rarr; {room.activeContract.endDate}
          </div>
        </div>
      )}
    </div>
  );
}

function RoomGridContent() {
  const [gridData, setGridData] = React.useState<RoomGridResponse | null>(null);
  const [loading, setLoading] = React.useState(true);

  const [selectedBuildingId, setSelectedBuildingId] = React.useState<string>("");
  const [selectedStatus, setSelectedStatus] = React.useState<RoomStatusCode | "">("");
  const [searchKeyword, setSearchKeyword] = React.useState("");

  const [selectedRoomId, setSelectedRoomId] = React.useState<string | null>(null);
  const [selectedRoomDetail, setSelectedRoomDetail] = React.useState<RoomDetailItem | null>(null);
  const [detailLoading, setDetailLoading] = React.useState(false);
  const [uploadingImages, setUploadingImages] = React.useState(false);

  // Mobile drawer state
  const [mobileInspectorOpen, setMobileInspectorOpen] = React.useState(false);

  // FilePreviewModal state (NOTE-06)
  const [previewOpen, setPreviewOpen] = React.useState(false);
  const [previewIndex, setPreviewIndex] = React.useState(0);

  const loadRoomDetail = React.useCallback(async (roomId: string) => {
    setDetailLoading(true);
    try {
      const res = await roomsApi.getById(roomId);
      if (res.success && res.data) {
        setSelectedRoomDetail(res.data);
      }
    } catch {
      toast.error("Không thể tải thông tin chi tiết phòng.");
    } finally {
      setDetailLoading(false);
    }
  }, []);

  const loadGrid = React.useCallback(async () => {
    setLoading(true);
    try {
      const res = await roomsApi.getGrid({
        buildingId: selectedBuildingId || undefined,
        status: selectedStatus,
        search: searchKeyword,
      });

      if (res.success && res.data) {
        setGridData(res.data);

        // Tự động chọn ô phòng đầu tiên nếu chưa chọn ô nào
        const allCells = res.data.buildings.flatMap((b) => b.rooms);
        if (allCells.length > 0 && (!selectedRoomId || !allCells.some((c) => c.id === selectedRoomId))) {
          const firstId = allCells[0].id;
          setSelectedRoomId(firstId);
          void loadRoomDetail(firstId);
        } else if (allCells.length === 0) {
          setSelectedRoomId(null);
          setSelectedRoomDetail(null);
        }
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải sơ đồ phòng.");
      } else {
        toast.error("Không thể tải sơ đồ phòng.");
      }
    } finally {
      setLoading(false);
    }
  }, [selectedBuildingId, selectedStatus, searchKeyword, selectedRoomId, loadRoomDetail]);

  React.useEffect(() => {
    void loadGrid();
  }, [loadGrid]);

  const handleSelectCell = (cell: RoomGridCell) => {
    setSelectedRoomId(cell.id);
    void loadRoomDetail(cell.id);
    if (typeof window !== "undefined" && window.innerWidth < 1024) {
      setMobileInspectorOpen(true);
    }
  };

  const handleUploadFiles = async (files: File[]) => {
    if (!selectedRoomId) return;
    setUploadingImages(true);
    try {
      const res = await roomsApi.uploadImages(selectedRoomId, files);
      if (res.success && res.data) {
        toast.success(`Đã tải lên ${files.length} ảnh phòng thành công.`);
        setSelectedRoomDetail((prev) => (prev ? { ...prev, images: res.data! } : prev));
        await loadGrid();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Tải ảnh thất bại.");
      } else {
        toast.error("Tải ảnh thất bại.");
      }
    } finally {
      setUploadingImages(false);
    }
  };

  const handleSetPrimary = async (imageId: string) => {
    if (!selectedRoomId) return;
    try {
      const res = await roomsApi.setPrimaryImage(selectedRoomId, imageId);
      if (res.success && res.data) {
        toast.success("Đã đổi ảnh đại diện phòng.");
        setSelectedRoomDetail((prev) => (prev ? { ...prev, images: res.data! } : prev));
        await loadGrid();
      }
    } catch {
      toast.error("Không thể cập nhật ảnh đại diện.");
    }
  };

  const handleDeleteImage = async (imageId: string) => {
    if (!selectedRoomId) return;
    try {
      const res = await roomsApi.deleteImage(selectedRoomId, imageId);
      if (res.success && res.data) {
        toast.success("Đã xóa ảnh phòng.");
        setSelectedRoomDetail((prev) => (prev ? { ...prev, images: res.data! } : prev));
        await loadGrid();
      }
    } catch {
      toast.error("Không thể xóa ảnh phòng.");
    }
  };

  const previewFiles: PreviewFileItem[] = React.useMemo(() => {
    if (!selectedRoomDetail) return [];
    return selectedRoomDetail.images.map((img, idx) => ({
      id: img.id,
      url: resolveMediaUrl(img.imageUrl),
      title: `Phòng ${selectedRoomDetail.roomNumber} — Ảnh ${idx + 1}${img.isPrimary ? " (Ảnh đại diện)" : ""}`,
      type: "image",
    }));
  }, [selectedRoomDetail]);

  const summary = gridData?.summary ?? {
    totalRooms: 0,
    emptyCount: 0,
    occupiedCount: 0,
    depositedCount: 0,
    maintenanceCount: 0,
  };

  const buildingList = gridData?.buildings ?? [];

  return (
    <AppShell title="Sơ đồ Phòng trọ">
      <div className="space-y-5">
        {/* Top Bar: Building Switcher + Actions */}
        <div className="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-3">
          <div>
            <h1 className="text-2xl font-bold tracking-tight text-foreground">
              Sơ đồ Phòng trọ
            </h1>
            <p className="text-sm text-muted-foreground mt-0.5 tabular-nums">
              {summary.totalRooms} phòng · Quan sát trực quan 4 trạng thái &amp; quản lý ảnh phòng
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            {/* Building switcher pills */}
            <div className="inline-flex flex-wrap items-center gap-1 rounded-xl border border-border bg-card p-1">
              <button
                type="button"
                onClick={() => setSelectedBuildingId("")}
                className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-colors min-h-[36px] ${
                  selectedBuildingId === ""
                    ? "bg-primary text-primary-foreground"
                    : "text-muted-foreground hover:text-foreground"
                }`}
              >
                Tất cả dãy
              </button>
              {buildingList.map((b) => (
                <button
                  key={b.buildingId}
                  type="button"
                  onClick={() => setSelectedBuildingId(b.buildingId)}
                  className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-colors min-h-[36px] tabular-nums ${
                    selectedBuildingId === b.buildingId
                      ? "bg-primary text-primary-foreground"
                      : "text-muted-foreground hover:text-foreground"
                  }`}
                >
                  {b.buildingName} ({b.roomsCount})
                </button>
              ))}
            </div>

            <Button
              type="button"
              variant="outline"
              size="icon"
              aria-label="Làm mới sơ đồ"
              onClick={() => void loadGrid()}
              disabled={loading}
              className="h-11 w-11"
            >
              <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
            </Button>

            <Link href="/manage-rooms">
              <Button className="min-h-[44px] gap-1.5">
                <Plus className="h-4 w-4" />
                Thêm phòng
              </Button>
            </Link>
          </div>
        </div>

        {/* Status Filter Strip + Quick Search */}
        <div className="rounded-xl border border-border bg-card p-3 flex flex-col md:flex-row md:items-center md:justify-between gap-3">
          <div className="flex flex-wrap items-center gap-1.5">
            {(
              [
                { value: "", label: "Tất cả", count: summary.totalRooms, dot: "" },
                { value: "EMPTY", label: "Trống", count: summary.emptyCount, dot: "bg-emerald-500" },
                { value: "OCCUPIED", label: "Đang thuê", count: summary.occupiedCount, dot: "bg-sky-600" },
                { value: "DEPOSITED", label: "Đặt cọc", count: summary.depositedCount, dot: "bg-amber-500" },
                { value: "MAINTENANCE", label: "Bảo trì", count: summary.maintenanceCount, dot: "bg-rose-600" },
              ] as const
            ).map((pill) => {
              const active = selectedStatus === pill.value;
              return (
                <button
                  key={pill.label}
                  type="button"
                  onClick={() => setSelectedStatus(pill.value as RoomStatusCode | "")}
                  className={`inline-flex items-center gap-1.5 rounded-full px-3 py-1.5 text-xs font-medium border transition-colors min-h-[36px] tabular-nums ${
                    active
                      ? "bg-primary text-primary-foreground border-primary"
                      : "bg-background text-foreground border-border hover:bg-muted"
                  }`}
                >
                  {pill.dot && (
                    <span className={`h-2 w-2 rounded-full ${active ? "bg-white" : pill.dot}`} />
                  )}
                  <span>
                    {pill.label} ({pill.count})
                  </span>
                </button>
              );
            })}
          </div>

          <div className="relative w-full md:w-60">
            <Search className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
            <Input
              placeholder="Lọc phòng hoặc tên khách..."
              value={searchKeyword}
              onChange={(e) => setSearchKeyword(e.target.value)}
              className="pl-9 h-10 text-xs"
            />
          </div>
        </div>

        {/* Split Pane: Grid (8 cols) + Inspector Panel (4 cols on Desktop) */}
        <div className="grid grid-cols-1 lg:grid-cols-12 gap-5 items-start">
          {/* Left: Room Grid */}
          <div className="lg:col-span-8 space-y-6">
            {loading ? (
              <div className="rounded-xl border border-border bg-card py-16 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
                <Loader2 className="h-6 w-6 animate-spin text-primary" />
                Đang tải sơ đồ phòng...
              </div>
            ) : buildingList.every((b) => b.rooms.length === 0) ? (
              <div className="rounded-xl border border-dashed border-border bg-card py-14 text-center space-y-2 px-4">
                <p className="text-sm font-semibold text-foreground">Không có phòng nào khớp bộ lọc</p>
                <p className="text-xs text-muted-foreground">
                  Thử bỏ lọc trạng thái hoặc thêm phòng mới trong mục Quản lý phòng.
                </p>
              </div>
            ) : (
              buildingList
                .filter((group) => group.rooms.length > 0)
                .map((group) => (
                  <section key={group.buildingId} className="space-y-3">
                    <div className="flex items-center justify-between gap-2">
                      <h2 className="text-sm font-bold text-foreground">
                        {group.buildingName}
                        <span className="ml-2 font-normal text-xs text-muted-foreground">
                          · Quản lý: {group.managerName || "Chủ trọ"}
                        </span>
                      </h2>
                      <span className="text-xs text-muted-foreground tabular-nums">
                        {group.rooms.length} phòng hiển thị
                      </span>
                    </div>

                    <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-3 gap-3">
                      {group.rooms.map((cell) => {
                        const visual = getStatusVisual(cell.status);
                        const isSelected = cell.id === selectedRoomId;

                        return (
                          <button
                            key={cell.id}
                            type="button"
                            onClick={() => handleSelectCell(cell)}
                            className={`relative text-left rounded-xl border bg-card p-4 overflow-hidden transition-all focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary ${
                              isSelected
                                ? "border-primary ring-2 ring-primary/20 shadow-sm"
                                : "border-border hover:border-primary/50"
                            }`}
                          >
                            {/* Vạch màu nhận diện trạng thái bên trái (color-not-only) */}
                            <span
                              aria-hidden="true"
                              className={`absolute inset-y-0 left-0 w-1 ${visual.accentBar}`}
                            />

                            <div className="pl-2 space-y-2.5">
                              <div className="flex items-center justify-between gap-2">
                                <span className="text-base font-bold text-foreground">
                                  {cell.roomNumber}
                                </span>
                                <Badge variant={visual.badgeVariant} className="gap-1 text-[11px]">
                                  <span className={`h-1.5 w-1.5 rounded-full ${visual.dot}`} />
                                  {cell.statusLabel}
                                </Badge>
                              </div>

                              <div className="flex items-center gap-1.5 text-xs text-muted-foreground tabular-nums">
                                <Users className="h-3.5 w-3.5 shrink-0" />
                                <span>
                                  {cell.roomTypeLabel.replace("Phòng ", "")} · {cell.currentOccupants}/{cell.maxOccupants}
                                </span>
                              </div>

                              <div className="text-base font-bold text-foreground tabular-nums">
                                {formatVND(cell.basePrice)}
                                <span className="text-[11px] font-normal text-muted-foreground">
                                  /tháng
                                </span>
                              </div>

                              <div className="text-xs text-muted-foreground truncate min-h-[18px]">
                                {cell.representativeName
                                  ? cell.representativeName
                                  : `${cell.areaSquareMeters} m² · ${cell.imagesCount} ảnh`}
                              </div>

                              <div className="pt-2 border-t border-border/70 flex items-center justify-between text-[11px]">
                                <span className="text-muted-foreground tabular-nums">
                                  {cell.imagesCount > 0 ? `${cell.imagesCount} ảnh phòng` : "Chưa có ảnh"}
                                </span>
                                <span className="font-semibold text-primary inline-flex items-center gap-0.5">
                                  {isSelected ? "Đang xem" : "Chi tiết"}
                                  {!isSelected && <ArrowRight className="h-3 w-3" />}
                                </span>
                              </div>
                            </div>
                          </button>
                        );
                      })}
                    </div>
                  </section>
                ))
            )}
          </div>

          {/* Right: Desktop Sticky Inspector Panel */}
          <aside className="hidden lg:block lg:col-span-4 sticky top-20 rounded-2xl border border-border bg-card p-5 shadow-sm">
            <RoomInspectorBody
              room={selectedRoomDetail}
              loading={detailLoading}
              uploading={uploadingImages}
              onUploadFiles={handleUploadFiles}
              onSetPrimary={handleSetPrimary}
              onDeleteImage={handleDeleteImage}
              onOpenPreview={(idx) => {
                setPreviewIndex(idx);
                setPreviewOpen(true);
              }}
            />
          </aside>
        </div>

        {/* Mobile Inspector Sheet Drawer (< 1024px) */}
        <Sheet open={mobileInspectorOpen} onOpenChange={setMobileInspectorOpen}>
          <SheetContent side="right" className="w-full sm:max-w-md overflow-y-auto">
            <SheetHeader className="sr-only">
              <SheetTitle>Chi tiết phòng trọ</SheetTitle>
              <SheetDescription>Xem giá thuê, ảnh phòng và quản lý thư viện ảnh</SheetDescription>
            </SheetHeader>
            <div className="pt-4">
              <RoomInspectorBody
                room={selectedRoomDetail}
                loading={detailLoading}
                uploading={uploadingImages}
                onUploadFiles={handleUploadFiles}
                onSetPrimary={handleSetPrimary}
                onDeleteImage={handleDeleteImage}
                onOpenPreview={(idx) => {
                  setPreviewIndex(idx);
                  setPreviewOpen(true);
                }}
              />
            </div>
          </SheetContent>
        </Sheet>

        {/* Inline File Preview Modal (NOTE-06) */}
        <FilePreviewModal
          open={previewOpen}
          onOpenChange={setPreviewOpen}
          files={previewFiles}
          initialIndex={previewIndex}
        />
      </div>
    </AppShell>
  );
}

export default function RoomGridPage() {
  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER"]}>
      <React.Suspense
        fallback={
          <div className="min-h-screen flex items-center justify-center bg-background">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
          </div>
        }
      >
        <RoomGridContent />
      </React.Suspense>
    </RoleGuard>
  );
}
