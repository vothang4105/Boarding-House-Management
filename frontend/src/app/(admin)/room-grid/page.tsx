"use client";

import * as React from "react";
import { useRouter, useSearchParams } from "next/navigation";
import axios from "axios";
import { toast } from "sonner";
import {
  ArrowLeftRight,
  ArrowRight,
  BedDouble,
  Image as ImageIcon,
  LayoutGrid,
  List,
  Loader2,
  Pencil,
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
import {
  RoomCrudDialogs,
  type RoomEditableTarget,
} from "@/components/rooms/RoomCrudDialogs";
import { Button } from "@/components/ui/button";
import { Badge } from "@/components/ui/badge";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import {
  Sheet,
  SheetContent,
  SheetHeader,
  SheetTitle,
  SheetDescription,
} from "@/components/ui/sheet";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { buildingsApi, resolveMediaUrl, roomsApi } from "@/lib/api-client";
import { formatVND } from "@/lib/formatters";
import type {
  ApiResponse,
  BuildingItem,
  RoomDetailItem,
  RoomGridCell,
  RoomGridResponse,
  RoomItem,
  RoomStatusCode,
  RoomTypeCode,
} from "@/types/api";

const MAX_ROOM_IMAGES = 5;
const MAX_IMAGE_BYTES = 5 * 1024 * 1024;
const ALLOWED_MIME_TYPES = ["image/jpeg", "image/jpg", "image/png", "image/webp"];

type RoomsViewMode = "grid" | "list";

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
        accentBar: "bg-blue-600",
        dot: "bg-blue-600",
        badgeVariant: "info" as const,
        label: "Đang thuê",
      };
    case "DEPOSITED":
      return {
        accentBar: "bg-amber-500",
        dot: "bg-amber-600",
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
  onEditRoom: (room: RoomEditableTarget) => void;
  onChangeStatus: (room: RoomEditableTarget) => void;
  onDeleteRoom: (room: RoomEditableTarget) => void;
}

function RoomInspectorBody({
  room,
  loading,
  uploading,
  onUploadFiles,
  onSetPrimary,
  onDeleteImage,
  onOpenPreview,
  onEditRoom,
  onChangeStatus,
  onDeleteRoom,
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
      <div className="py-16 text-center px-4">
        <p className="text-sm font-semibold text-foreground">Chọn một phòng để xem chi tiết</p>
      </div>
    );
  }

  const statusVisual = getStatusVisual(room.status);
  const remainingSlots = Math.max(0, MAX_ROOM_IMAGES - room.images.length);
  const editableTarget: RoomEditableTarget = {
    id: room.id,
    buildingId: room.buildingId,
    roomNumber: room.roomNumber,
    roomType: room.roomType,
    areaSquareMeters: room.areaSquareMeters,
    basePrice: room.basePrice,
    status: room.status,
  };

  const handleFileChange = (event: React.ChangeEvent<HTMLInputElement>) => {
    const selected = Array.from(event.target.files ?? []);
    event.target.value = "";
    if (selected.length === 0) return;

    if (selected.length > remainingSlots) {
      toast.error(
        `Phòng chỉ còn tối đa ${remainingSlots} vị trí ảnh, giới hạn ${MAX_ROOM_IMAGES} ảnh mỗi phòng.`
      );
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
      {/* Header phòng + thao tác CRUD ngay tại chỗ */}
      <div className="space-y-3">
        <div className="flex items-start justify-between gap-2">
          <div className="min-w-0">
            <div className="flex items-center gap-2 flex-wrap">
              <h2 className="text-xl font-bold text-foreground">Phòng {room.roomNumber}</h2>
              <Badge variant={statusVisual.badgeVariant}>{room.statusLabel}</Badge>
            </div>
            <p className="text-xs text-muted-foreground mt-1">
              {room.buildingName} · {room.roomTypeLabel} · {room.maxOccupants} người
            </p>
          </div>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => onEditRoom(editableTarget)}
            className="min-h-[38px] gap-1.5 text-xs flex-1"
          >
            <Pencil className="h-3.5 w-3.5" />
            Sửa phòng
          </Button>
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={room.status === "OCCUPIED"}
            onClick={() => onChangeStatus(editableTarget)}
            className="min-h-[38px] gap-1.5 text-xs flex-1"
          >
            <ArrowLeftRight className="h-3.5 w-3.5" />
            Trạng thái
          </Button>
          <Button
            type="button"
            variant="ghost"
            size="icon"
            aria-label={`Xóa phòng ${room.roomNumber}`}
            disabled={room.status === "OCCUPIED"}
            onClick={() => onDeleteRoom(editableTarget)}
            className="h-[38px] w-[38px] text-destructive hover:text-destructive hover:bg-destructive/10 shrink-0"
          >
            <Trash2 className="h-4 w-4" />
          </Button>
        </div>
      </div>

      {/* Thẻ giá thuê Trust Teal */}
      <div
        className="rounded-xl p-4 text-white space-y-3 border border-teal-700/20 shadow-xs"
        style={{ background: "linear-gradient(135deg, #0F766E 0%, #0D9488 100%)" }}
      >
        <div className="flex items-center justify-between gap-2 text-xs">
          <button
            type="button"
            disabled={room.images.length === 0}
            title="Xem ảnh phòng"
            onClick={() => onOpenPreview(0)}
            className="inline-flex items-center gap-1.5 rounded-lg bg-white/18 px-2.5 py-1 font-medium text-white hover:bg-white/25 disabled:opacity-50 transition-colors"
          >
            <ImageIcon className="h-3.5 w-3.5" />
            <span>{room.images.length} ảnh phòng</span>
          </button>
          <span className="text-teal-50/90 tabular-nums font-medium">
            {room.areaSquareMeters} m&sup2;
          </span>
        </div>

        <div className="flex flex-wrap items-end justify-between gap-2">
          <div className="min-w-0">
            <div className="text-[11px] text-teal-50/85">Giá thuê niêm yết</div>
            <div className="text-xl xl:text-2xl font-bold tabular-nums tracking-tight whitespace-nowrap">
              {formatVND(room.basePrice)}
              <span className="text-xs font-normal text-teal-50/85">/tháng</span>
            </div>
          </div>
          <span className="rounded-lg bg-white/20 border border-white/25 px-2.5 py-1 text-[11px] font-semibold text-white whitespace-nowrap">
            Đặt cọc 1 tháng
          </span>
        </div>
      </div>

      {/* Thư viện ảnh phòng */}
      <div className="space-y-2.5">
        <div className="flex items-center justify-between gap-2">
          <span className="text-xs font-semibold uppercase tracking-wider text-muted-foreground tabular-nums">
            Thư viện ảnh · {room.images.length}/{MAX_ROOM_IMAGES}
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
            <p className="text-xs font-medium text-foreground">Tải ảnh phòng</p>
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

      {/* Bảng đơn giá dịch vụ cố định */}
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

      {/* Hợp đồng hiện tại */}
      {room.activeContract && (
        <div className="rounded-xl border border-sky-200 bg-sky-50/70 p-3.5 space-y-1.5 text-xs">
          <div className="flex items-center justify-between">
            <span className="font-semibold text-sky-900">Hợp đồng đang hiệu lực</span>
            <Badge variant="info">{room.activeContract.contractCode}</Badge>
          </div>
          <div className="text-sky-900/90 tabular-nums">
            Đại diện: <strong>{room.activeContract.representativeName}</strong> ·{" "}
            {room.activeContract.currentOccupants}/{room.maxOccupants} người
          </div>
          <div className="text-sky-800/80 tabular-nums">
            Hiệu lực: {room.activeContract.startDate} &rarr; {room.activeContract.endDate}
          </div>
        </div>
      )}
    </div>
  );
}

function UnifiedRoomsContent() {
  const router = useRouter();
  const searchParams = useSearchParams();

  const initialView: RoomsViewMode =
    searchParams.get("view") === "list" ? "list" : "grid";
  const initialBuildingId = searchParams.get("buildingId") ?? "";

  const [viewMode, setViewMode] = React.useState<RoomsViewMode>(initialView);
  const [buildings, setBuildings] = React.useState<BuildingItem[]>([]);

  // Shared filters across both Grid & List
  const [selectedBuildingId, setSelectedBuildingId] = React.useState<string>(initialBuildingId);
  const [selectedStatus, setSelectedStatus] = React.useState<RoomStatusCode | "">("");
  const [selectedRoomType, setSelectedRoomType] = React.useState<RoomTypeCode | "">("");
  const [searchKeyword, setSearchKeyword] = React.useState("");

  // Grid state
  const [gridData, setGridData] = React.useState<RoomGridResponse | null>(null);
  const [gridLoading, setGridLoading] = React.useState(true);

  // List state
  const [listRooms, setListRooms] = React.useState<RoomItem[]>([]);
  const [listTotalCount, setListTotalCount] = React.useState(0);
  const [page, setPage] = React.useState(1);
  const [totalPages, setTotalPages] = React.useState(1);
  const [listLoading, setListLoading] = React.useState(false);

  // Inspector & Photos state
  const [selectedRoomId, setSelectedRoomId] = React.useState<string | null>(null);
  const [selectedRoomDetail, setSelectedRoomDetail] = React.useState<RoomDetailItem | null>(null);
  const [detailLoading, setDetailLoading] = React.useState(false);
  const [uploadingImages, setUploadingImages] = React.useState(false);
  const [inspectorSheetOpen, setInspectorSheetOpen] = React.useState(false);
  const [previewOpen, setPreviewOpen] = React.useState(false);
  const [previewIndex, setPreviewIndex] = React.useState(0);

  // CRUD Dialogs state
  const [formOpen, setFormOpen] = React.useState(false);
  const [editingRoom, setEditingRoom] = React.useState<RoomEditableTarget | null>(null);
  const [statusRoom, setStatusRoom] = React.useState<RoomEditableTarget | null>(null);
  const [deletingRoom, setDeletingRoom] = React.useState<RoomEditableTarget | null>(null);

  React.useEffect(() => {
    const paramView: RoomsViewMode = searchParams.get("view") === "list" ? "list" : "grid";
    const paramBuilding = searchParams.get("buildingId") ?? "";
    setViewMode(paramView);
    if (paramBuilding) {
      setSelectedBuildingId(paramBuilding);
    }
  }, [searchParams]);

  const loadBuildings = React.useCallback(async () => {
    try {
      const res = await buildingsApi.list();
      if (res.success && res.data) {
        setBuildings(res.data);
      }
    } catch {
      // Lỗi hiển thị ở loadGrid / loadList
    }
  }, []);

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
    setGridLoading(true);
    try {
      const res = await roomsApi.getGrid({
        buildingId: selectedBuildingId || undefined,
        status: selectedStatus,
        search: searchKeyword,
      });

      if (res.success && res.data) {
        setGridData(res.data);

        const allCells = res.data.buildings.flatMap((b) =>
          selectedRoomType ? b.rooms.filter((r) => r.roomType === selectedRoomType) : b.rooms
        );
        if (
          allCells.length > 0 &&
          (!selectedRoomId || !allCells.some((c) => c.id === selectedRoomId))
        ) {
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
      setGridLoading(false);
    }
  }, [selectedBuildingId, selectedStatus, selectedRoomType, searchKeyword, selectedRoomId, loadRoomDetail]);

  const loadList = React.useCallback(async () => {
    setListLoading(true);
    try {
      const res = await roomsApi.list({
        buildingId: selectedBuildingId || undefined,
        roomType: selectedRoomType,
        status: selectedStatus,
        search: searchKeyword,
        page,
        pageSize: 20,
      });

      if (res.success && res.data) {
        setListRooms(res.data.items);
        setListTotalCount(res.data.totalCount);
        setTotalPages(Math.max(1, res.data.totalPages));
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải danh sách phòng.");
      } else {
        toast.error("Không thể tải danh sách phòng.");
      }
    } finally {
      setListLoading(false);
    }
  }, [selectedBuildingId, selectedRoomType, selectedStatus, searchKeyword, page]);

  React.useEffect(() => {
    void loadBuildings();
  }, [loadBuildings]);

  React.useEffect(() => {
    void loadGrid();
  }, [loadGrid]);

  React.useEffect(() => {
    if (viewMode === "list") {
      void loadList();
    }
  }, [viewMode, loadList]);

  const handleSwitchView = (nextView: RoomsViewMode) => {
    setViewMode(nextView);
    const params = new URLSearchParams();
    if (nextView === "list") params.set("view", "list");
    if (selectedBuildingId) params.set("buildingId", selectedBuildingId);
    const qs = params.toString();
    router.replace(qs ? `/room-grid?${qs}` : "/room-grid", { scroll: false });
  };

  const handleRefreshAll = async () => {
    await Promise.all([
      loadBuildings(),
      loadGrid(),
      viewMode === "list" ? loadList() : Promise.resolve(),
      selectedRoomId ? loadRoomDetail(selectedRoomId) : Promise.resolve(),
    ]);
  };

  const handleSelectCell = (cell: RoomGridCell) => {
    setSelectedRoomId(cell.id);
    void loadRoomDetail(cell.id);
    if (typeof window !== "undefined" && window.innerWidth < 1024) {
      setInspectorSheetOpen(true);
    }
  };

  const handleOpenInspectorFromList = (roomId: string) => {
    setSelectedRoomId(roomId);
    void loadRoomDetail(roomId);
    setInspectorSheetOpen(true);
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

  const handleCrudSaved = async (savedRoomId?: string) => {
    await Promise.all([
      loadBuildings(),
      loadGrid(),
      viewMode === "list" ? loadList() : Promise.resolve(),
    ]);
    const targetId = savedRoomId || selectedRoomId;
    if (targetId) {
      setSelectedRoomId(targetId);
      await loadRoomDetail(targetId);
    }
  };

  const handleCrudDeleted = async (deletedRoomId: string) => {
    if (selectedRoomId === deletedRoomId) {
      setSelectedRoomId(null);
      setSelectedRoomDetail(null);
      setInspectorSheetOpen(false);
    }
    await Promise.all([
      loadBuildings(),
      loadGrid(),
      viewMode === "list" ? loadList() : Promise.resolve(),
    ]);
  };

  const previewFiles: PreviewFileItem[] = React.useMemo(() => {
    if (!selectedRoomDetail) return [];
    return selectedRoomDetail.images.map((img, idx) => ({
      id: img.id,
      url: resolveMediaUrl(img.imageUrl),
      title: `Phòng ${selectedRoomDetail.roomNumber} — Ảnh ${idx + 1}`,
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

  const filteredBuildingGroups = React.useMemo(() => {
    const raw = gridData?.buildings ?? [];
    if (!selectedRoomType) return raw;
    return raw.map((group) => ({
      ...group,
      rooms: group.rooms.filter((r) => r.roomType === selectedRoomType),
    }));
  }, [gridData, selectedRoomType]);

  const isLoading = viewMode === "grid" ? gridLoading : listLoading;

  return (
    <AppShell title="Phòng trọ">
      <div className="space-y-5">
        {/* Top Bar: Title + [Sơ đồ | Danh sách] Toggle + Refresh + Thêm phòng */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <h1 className="text-2xl font-bold tracking-tight text-foreground">Phòng trọ</h1>

          <div className="flex flex-wrap items-center gap-2">
            <div
              role="tablist"
              aria-label="Chế độ hiển thị phòng"
              className="inline-flex items-center rounded-xl border border-border bg-card p-1"
            >
              <button
                type="button"
                role="tab"
                aria-selected={viewMode === "grid"}
                onClick={() => handleSwitchView("grid")}
                className={`inline-flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-medium transition-colors min-h-[36px] ${
                  viewMode === "grid"
                    ? "bg-primary text-primary-foreground shadow-xs"
                    : "text-muted-foreground hover:text-foreground"
                }`}
              >
                <LayoutGrid className="h-3.5 w-3.5" />
                <span>Sơ đồ</span>
              </button>
              <button
                type="button"
                role="tab"
                aria-selected={viewMode === "list"}
                onClick={() => handleSwitchView("list")}
                className={`inline-flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-medium transition-colors min-h-[36px] ${
                  viewMode === "list"
                    ? "bg-primary text-primary-foreground shadow-xs"
                    : "text-muted-foreground hover:text-foreground"
                }`}
              >
                <List className="h-3.5 w-3.5" />
                <span>Danh sách</span>
              </button>
            </div>

            <Button
              type="button"
              variant="outline"
              size="icon"
              aria-label="Làm mới dữ liệu phòng"
              onClick={() => void handleRefreshAll()}
              disabled={isLoading}
              className="h-11 w-11"
            >
              <RefreshCw className={`h-4 w-4 ${isLoading ? "animate-spin" : ""}`} />
            </Button>

            <Button
              type="button"
              onClick={() => {
                setEditingRoom(null);
                setFormOpen(true);
              }}
              disabled={buildings.length === 0}
              className="min-h-[44px] gap-1.5"
            >
              <Plus className="h-4 w-4" />
              Thêm phòng
            </Button>
          </div>
        </div>

        {/* Unified Filter Bar: Building Switcher + Status Pills + Room Type + Search */}
        <div className="rounded-xl border border-border bg-card p-3 space-y-3">
          {/* Row 1: Building pills */}
          <div className="flex flex-wrap items-center gap-1.5">
            <button
              type="button"
              onClick={() => {
                setSelectedBuildingId("");
                setPage(1);
              }}
              className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-colors min-h-[36px] ${
                selectedBuildingId === ""
                  ? "bg-primary text-primary-foreground"
                  : "bg-muted/60 text-muted-foreground hover:text-foreground"
              }`}
            >
              Tất cả dãy
            </button>
            {buildings.map((b) => (
              <button
                key={b.id}
                type="button"
                onClick={() => {
                  setSelectedBuildingId(b.id);
                  setPage(1);
                }}
                className={`rounded-lg px-3 py-1.5 text-xs font-medium transition-colors min-h-[36px] tabular-nums ${
                  selectedBuildingId === b.id
                    ? "bg-primary text-primary-foreground"
                    : "bg-muted/60 text-muted-foreground hover:text-foreground"
                }`}
              >
                {b.name} · {b.activeRoomsCount}
              </button>
            ))}
          </div>

          {/* Row 2: Status pills + Room Type + Search */}
          <div className="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-2.5 pt-2 border-t border-border/70">
            <div className="flex flex-wrap items-center gap-1.5">
              {(
                [
                  { value: "", label: "Tất cả", count: summary.totalRooms, dot: "" },
                  { value: "EMPTY", label: "Trống", count: summary.emptyCount, dot: "bg-emerald-500" },
                  {
                    value: "OCCUPIED",
                    label: "Đang thuê",
                    count: summary.occupiedCount,
                    dot: "bg-blue-600",
                  },
                  {
                    value: "DEPOSITED",
                    label: "Đặt cọc",
                    count: summary.depositedCount,
                    dot: "bg-amber-600",
                  },
                  {
                    value: "MAINTENANCE",
                    label: "Bảo trì",
                    count: summary.maintenanceCount,
                    dot: "bg-rose-600",
                  },
                ] as const
              ).map((pill) => {
                const active = selectedStatus === pill.value;
                return (
                  <button
                    key={pill.label}
                    type="button"
                    onClick={() => {
                      setSelectedStatus(pill.value as RoomStatusCode | "");
                      setPage(1);
                    }}
                    className={`inline-flex items-center gap-1.5 rounded-full px-3 py-1.5 text-xs font-medium border transition-colors min-h-[36px] tabular-nums ${
                      active
                        ? "bg-primary text-primary-foreground border-primary"
                        : "bg-background text-foreground border-border hover:bg-muted"
                    }`}
                  >
                    {pill.dot && (
                      <span
                        className={`h-2 w-2 rounded-full ${active ? "bg-white" : pill.dot}`}
                      />
                    )}
                    <span>
                      {pill.label} · {pill.count}
                    </span>
                  </button>
                );
              })}
            </div>

            <div className="flex flex-col sm:flex-row items-stretch sm:items-center gap-2">
              <select
                aria-label="Lọc theo loại phòng"
                value={selectedRoomType}
                onChange={(e) => {
                  setSelectedRoomType(e.target.value as RoomTypeCode | "");
                  setPage(1);
                }}
                className="h-10 rounded-md border border-input bg-background px-3 text-xs text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
              >
                <option value="">Tất cả loại phòng</option>
                <option value="SINGLE">Phòng Đơn · 1 người</option>
                <option value="DOUBLE">Phòng Đôi · 2 người</option>
                <option value="FAMILY">Phòng Gia đình · 4 người</option>
              </select>

              <div className="relative w-full sm:w-56">
                <Search className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                <Input
                  placeholder="Tìm mã phòng, khách thuê..."
                  value={searchKeyword}
                  onChange={(e) => {
                    setSearchKeyword(e.target.value);
                    setPage(1);
                  }}
                  className="pl-9 h-10 text-xs"
                />
              </div>
            </div>
          </div>
        </div>

        {/* VIEW 1: GRID + STICKY INSPECTOR */}
        {viewMode === "grid" ? (
          <div className="grid grid-cols-1 lg:grid-cols-12 gap-5 items-start">
            {/* Left: Room Grid */}
            <div className="lg:col-span-8 space-y-6">
              {gridLoading ? (
                <div className="rounded-xl border border-border bg-card py-16 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
                  <Loader2 className="h-6 w-6 animate-spin text-primary" />
                  Đang tải sơ đồ phòng...
                </div>
              ) : filteredBuildingGroups.every((b) => b.rooms.length === 0) ? (
                <div className="rounded-xl border border-dashed border-border bg-card py-14 text-center space-y-3 px-4">
                  <p className="text-sm font-semibold text-foreground">
                    Không có phòng nào khớp bộ lọc
                  </p>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={() => {
                      setSelectedBuildingId("");
                      setSelectedStatus("");
                      setSelectedRoomType("");
                      setSearchKeyword("");
                    }}
                  >
                    Đặt lại bộ lọc
                  </Button>
                </div>
              ) : (
                filteredBuildingGroups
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
                                    {cell.roomTypeLabel.replace("Phòng ", "")} ·{" "}
                                    {cell.currentOccupants}/{cell.maxOccupants}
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
                                    {cell.imagesCount > 0
                                      ? `${cell.imagesCount} ảnh phòng`
                                      : "Chưa có ảnh"}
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
                onEditRoom={(target) => {
                  setEditingRoom(target);
                  setFormOpen(true);
                }}
                onChangeStatus={(target) => setStatusRoom(target)}
                onDeleteRoom={(target) => setDeletingRoom(target)}
              />
            </aside>
          </div>
        ) : (
          /* VIEW 2: LIST TABLE + MOBILE CARDS */
          <Card className="border-border shadow-sm">
            <CardHeader className="pb-3">
              <CardTitle className="text-base sm:text-lg tabular-nums">
                Danh sách phòng · {listTotalCount}
              </CardTitle>
            </CardHeader>

            <CardContent>
              {listLoading ? (
                <div className="py-12 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
                  <Loader2 className="h-6 w-6 animate-spin text-primary" />
                  Đang tải danh sách phòng...
                </div>
              ) : listRooms.length === 0 ? (
                <div className="py-12 text-center space-y-3">
                  <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-muted text-muted-foreground">
                    <BedDouble className="h-6 w-6" />
                  </div>
                  <p className="text-sm font-semibold text-foreground">
                    Không tìm thấy phòng phù hợp
                  </p>
                </div>
              ) : (
                <>
                  {/* Desktop Table */}
                  <div className="hidden md:block">
                    <Table>
                      <TableHeader>
                        <TableRow>
                          <TableHead>Mã phòng</TableHead>
                          <TableHead>Dãy trọ</TableHead>
                          <TableHead>Loại &amp; Sức chứa</TableHead>
                          <TableHead>Diện tích</TableHead>
                          <TableHead>Giá thuê / tháng</TableHead>
                          <TableHead>Trạng thái</TableHead>
                          <TableHead className="text-right">Thao tác</TableHead>
                        </TableRow>
                      </TableHeader>
                      <TableBody>
                        {listRooms.map((room) => {
                          const visual = getStatusVisual(room.status);
                          const target: RoomEditableTarget = {
                            id: room.id,
                            buildingId: room.buildingId,
                            roomNumber: room.roomNumber,
                            roomType: room.roomType,
                            areaSquareMeters: room.areaSquareMeters,
                            basePrice: room.basePrice,
                            status: room.status,
                          };
                          return (
                            <TableRow key={room.id}>
                              <TableCell className="font-bold text-foreground">
                                {room.roomNumber}
                              </TableCell>
                              <TableCell className="text-sm text-muted-foreground">
                                {room.buildingName}
                              </TableCell>
                              <TableCell>
                                <div className="text-sm font-medium text-foreground">
                                  {room.roomTypeLabel}
                                </div>
                                <div className="text-xs text-muted-foreground tabular-nums">
                                  Tối đa {room.maxOccupants} người
                                </div>
                              </TableCell>
                              <TableCell className="tabular-nums text-sm">
                                {room.areaSquareMeters} m&sup2;
                              </TableCell>
                              <TableCell className="font-semibold text-primary tabular-nums">
                                {formatVND(room.basePrice)}
                              </TableCell>
                              <TableCell>
                                <Badge variant={visual.badgeVariant}>{room.statusLabel}</Badge>
                                {room.activeRepresentativeName && (
                                  <div className="text-[11px] text-muted-foreground mt-1">
                                    {room.activeRepresentativeName}
                                  </div>
                                )}
                              </TableCell>
                              <TableCell className="text-right">
                                <div className="inline-flex items-center gap-1">
                                  <Button
                                    type="button"
                                    variant="ghost"
                                    size="icon"
                                    aria-label={`Ảnh và chi tiết phòng ${room.roomNumber}`}
                                    title="Ảnh & chi tiết phòng"
                                    onClick={() => handleOpenInspectorFromList(room.id)}
                                    className="h-9 w-9 text-primary"
                                  >
                                    <ImageIcon className="h-4 w-4" />
                                  </Button>
                                  <Button
                                    type="button"
                                    variant="ghost"
                                    size="icon"
                                    aria-label={`Đổi trạng thái phòng ${room.roomNumber}`}
                                    title="Đổi trạng thái"
                                    disabled={room.status === "OCCUPIED"}
                                    onClick={() => setStatusRoom(target)}
                                    className="h-9 w-9"
                                  >
                                    <ArrowLeftRight className="h-4 w-4" />
                                  </Button>
                                  <Button
                                    type="button"
                                    variant="ghost"
                                    size="icon"
                                    aria-label={`Chỉnh sửa phòng ${room.roomNumber}`}
                                    title="Chỉnh sửa phòng"
                                    onClick={() => {
                                      setEditingRoom(target);
                                      setFormOpen(true);
                                    }}
                                    className="h-9 w-9"
                                  >
                                    <Pencil className="h-4 w-4" />
                                  </Button>
                                  <Button
                                    type="button"
                                    variant="ghost"
                                    size="icon"
                                    aria-label={`Xóa phòng ${room.roomNumber}`}
                                    title="Xóa phòng"
                                    disabled={room.status === "OCCUPIED"}
                                    onClick={() => setDeletingRoom(target)}
                                    className="h-9 w-9 text-destructive hover:text-destructive hover:bg-destructive/10"
                                  >
                                    <Trash2 className="h-4 w-4" />
                                  </Button>
                                </div>
                              </TableCell>
                            </TableRow>
                          );
                        })}
                      </TableBody>
                    </Table>
                  </div>

                  {/* Mobile Cards */}
                  <div className="space-y-3 md:hidden">
                    {listRooms.map((room) => {
                      const visual = getStatusVisual(room.status);
                      const target: RoomEditableTarget = {
                        id: room.id,
                        buildingId: room.buildingId,
                        roomNumber: room.roomNumber,
                        roomType: room.roomType,
                        areaSquareMeters: room.areaSquareMeters,
                        basePrice: room.basePrice,
                        status: room.status,
                      };
                      return (
                        <div
                          key={room.id}
                          className="rounded-xl border border-border bg-background/60 p-4 space-y-3"
                        >
                          <div className="flex items-start justify-between gap-2">
                            <div>
                              <div className="text-base font-bold text-foreground">
                                {room.roomNumber}
                              </div>
                              <div className="text-xs text-muted-foreground">
                                {room.buildingName}
                              </div>
                            </div>
                            <Badge variant={visual.badgeVariant}>{room.statusLabel}</Badge>
                          </div>

                          <div className="grid grid-cols-2 gap-2 text-xs">
                            <div>
                              <span className="text-muted-foreground">Loại phòng: </span>
                              <strong className="text-foreground">{room.roomTypeLabel}</strong>
                            </div>
                            <div className="tabular-nums">
                              <span className="text-muted-foreground">Sức chứa: </span>
                              <strong className="text-foreground">
                                {room.maxOccupants} người
                              </strong>
                            </div>
                            <div className="tabular-nums">
                              <span className="text-muted-foreground">Diện tích: </span>
                              <strong className="text-foreground">
                                {room.areaSquareMeters} m&sup2;
                              </strong>
                            </div>
                            <div className="tabular-nums">
                              <span className="text-muted-foreground">Giá thuê: </span>
                              <strong className="text-primary">{formatVND(room.basePrice)}</strong>
                            </div>
                          </div>

                          <div className="flex items-center gap-2 pt-2 border-t border-border">
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              onClick={() => handleOpenInspectorFromList(room.id)}
                              className="min-h-[42px] gap-1.5 text-xs"
                            >
                              <ImageIcon className="h-3.5 w-3.5" />
                              Ảnh
                            </Button>
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              disabled={room.status === "OCCUPIED"}
                              onClick={() => setStatusRoom(target)}
                              className="flex-1 min-h-[42px] gap-1.5 text-xs"
                            >
                              <ArrowLeftRight className="h-3.5 w-3.5" />
                              Trạng thái
                            </Button>
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              onClick={() => {
                                setEditingRoom(target);
                                setFormOpen(true);
                              }}
                              className="flex-1 min-h-[42px] gap-1.5 text-xs"
                            >
                              <Pencil className="h-3.5 w-3.5" />
                              Sửa
                            </Button>
                            <Button
                              type="button"
                              variant="ghost"
                              size="icon"
                              aria-label={`Xóa phòng ${room.roomNumber}`}
                              disabled={room.status === "OCCUPIED"}
                              onClick={() => setDeletingRoom(target)}
                              className="h-[42px] w-[42px] text-destructive"
                            >
                              <Trash2 className="h-4 w-4" />
                            </Button>
                          </div>
                        </div>
                      );
                    })}
                  </div>

                  {/* Pagination */}
                  {totalPages > 1 && (
                    <div className="flex items-center justify-between pt-4 border-t border-border mt-4 text-xs">
                      <span className="text-muted-foreground tabular-nums">
                        Trang {page} / {totalPages}
                      </span>
                      <div className="flex items-center gap-2">
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          disabled={page <= 1}
                          onClick={() => setPage((p) => Math.max(1, p - 1))}
                          className="min-h-[38px]"
                        >
                          Trang trước
                        </Button>
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          disabled={page >= totalPages}
                          onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                          className="min-h-[38px]"
                        >
                          Trang sau
                        </Button>
                      </div>
                    </div>
                  )}
                </>
              )}
            </CardContent>
          </Card>
        )}

        {/* Inspector Sheet Drawer (Mobile ở chế độ Sơ đồ & cả Desktop/Mobile khi bấm Ảnh ở chế độ Danh sách) */}
        <Sheet open={inspectorSheetOpen} onOpenChange={setInspectorSheetOpen}>
          <SheetContent side="right" className="w-full sm:max-w-md overflow-y-auto">
            <SheetHeader className="sr-only">
              <SheetTitle>Chi tiết phòng trọ</SheetTitle>
              <SheetDescription>Xem giá thuê, ảnh phòng và thao tác phòng</SheetDescription>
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
                onEditRoom={(target) => {
                  setEditingRoom(target);
                  setFormOpen(true);
                }}
                onChangeStatus={(target) => setStatusRoom(target)}
                onDeleteRoom={(target) => setDeletingRoom(target)}
              />
            </div>
          </SheetContent>
        </Sheet>

        {/* Inline File Preview Modal */}
        <FilePreviewModal
          open={previewOpen}
          onOpenChange={setPreviewOpen}
          files={previewFiles}
          initialIndex={previewIndex}
        />

        {/* In-Place Room CRUD Dialogs */}
        <RoomCrudDialogs
          buildings={buildings}
          defaultBuildingId={selectedBuildingId}
          formOpen={formOpen}
          onFormOpenChange={setFormOpen}
          editingRoom={editingRoom}
          statusRoom={statusRoom}
          onCloseStatusDialog={() => setStatusRoom(null)}
          deletingRoom={deletingRoom}
          onCloseDeleteDialog={() => setDeletingRoom(null)}
          onSaved={handleCrudSaved}
          onDeleted={handleCrudDeleted}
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
        <UnifiedRoomsContent />
      </React.Suspense>
    </RoleGuard>
  );
}
