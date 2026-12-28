"use client";

import * as React from "react";
import { useSearchParams } from "next/navigation";
import axios from "axios";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { toast } from "sonner";
import {
  ArrowLeftRight,
  BedDouble,
  Loader2,
  Pencil,
  Plus,
  RefreshCw,
  Search,
  Trash2,
} from "lucide-react";
import { AppShell } from "@/components/layout/AppShell";
import { RoleGuard } from "@/components/auth/RoleGuard";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Button } from "@/components/ui/button";
import { Badge } from "@/components/ui/badge";
import { Input } from "@/components/ui/input";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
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
import { buildingsApi, roomsApi } from "@/lib/api-client";
import { formatVND, formatVNDInput, parseVNDInput } from "@/lib/formatters";
import type {
  ApiResponse,
  BuildingItem,
  RoomItem,
  RoomStatusCode,
  RoomTypeCode,
} from "@/types/api";

const CAPACITY_BY_TYPE: Record<RoomTypeCode, number> = {
  SINGLE: 1,
  DOUBLE: 2,
  FAMILY: 4,
};

const roomFormSchema = z.object({
  buildingId: z.string().min(1, "Vui lòng chọn dãy trọ."),
  floor: z
    .number({ message: "Vui lòng nhập số tầng hợp lệ." })
    .int("Số tầng phải là số nguyên.")
    .min(1, "Số tầng hợp lệ từ 1 đến 99.")
    .max(99, "Số tầng hợp lệ từ 1 đến 99."),
  roomNumber: z
    .string()
    .trim()
    .max(20, "Mã phòng không vượt quá 20 ký tự."),
  roomType: z.enum(["SINGLE", "DOUBLE", "FAMILY"]),
  areaSquareMeters: z
    .number({ message: "Vui lòng nhập diện tích hợp lệ." })
    .positive("Diện tích phải lớn hơn 0 m².")
    .max(999.99, "Diện tích không hợp lệ."),
  basePrice: z
    .number({ message: "Vui lòng nhập giá phòng hợp lệ." })
    .min(0, "Giá thuê không được âm."),
  status: z.enum(["EMPTY", "OCCUPIED", "DEPOSITED", "MAINTENANCE"]),
});

type RoomFormValues = z.infer<typeof roomFormSchema>;

function getStatusBadgeVariant(
  status: RoomStatusCode
): "success" | "info" | "warning" | "destructive" {
  switch (status) {
    case "EMPTY":
      return "success";
    case "OCCUPIED":
      return "info";
    case "DEPOSITED":
      return "warning";
    case "MAINTENANCE":
      return "destructive";
  }
}

function ManageRoomsContent() {
  const searchParams = useSearchParams();
  const initialBuildingId = searchParams.get("buildingId") ?? "";

  const [buildings, setBuildings] = React.useState<BuildingItem[]>([]);
  const [rooms, setRooms] = React.useState<RoomItem[]>([]);
  const [totalCount, setTotalCount] = React.useState(0);
  const [page, setPage] = React.useState(1);
  const [totalPages, setTotalPages] = React.useState(1);
  const [loading, setLoading] = React.useState(true);

  // Bộ lọc
  const [filterBuildingId, setFilterBuildingId] = React.useState(initialBuildingId);
  const [filterRoomType, setFilterRoomType] = React.useState<RoomTypeCode | "">("");
  const [filterStatus, setFilterStatus] = React.useState<RoomStatusCode | "">("");
  const [searchKeyword, setSearchKeyword] = React.useState("");

  // Dialogs
  const [formOpen, setFormOpen] = React.useState(false);
  const [editingRoom, setEditingRoom] = React.useState<RoomItem | null>(null);
  const [previewRoomCode, setPreviewRoomCode] = React.useState("");
  const [loadingPreviewCode, setLoadingPreviewCode] = React.useState(false);
  const [statusRoom, setStatusRoom] = React.useState<RoomItem | null>(null);
  const [nextStatus, setNextStatus] = React.useState<RoomStatusCode>("EMPTY");
  const [updatingStatus, setUpdatingStatus] = React.useState(false);
  const [deletingRoom, setDeletingRoom] = React.useState<RoomItem | null>(null);
  const [deleting, setDeleting] = React.useState(false);

  const {
    register,
    handleSubmit,
    reset,
    watch,
    setValue,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<RoomFormValues>({
    resolver: zodResolver(roomFormSchema),
    defaultValues: {
      buildingId: initialBuildingId,
      floor: 1,
      roomNumber: "",
      roomType: "SINGLE",
      areaSquareMeters: 20,
      basePrice: 2500000,
      status: "EMPTY",
    },
  });

  const watchedRoomType = watch("roomType");
  const watchedBuildingId = watch("buildingId");
  const watchedFloor = watch("floor");
  const watchedBasePrice = watch("basePrice");
  const computedMaxOccupants = CAPACITY_BY_TYPE[watchedRoomType] ?? 1;

  const loadBuildings = React.useCallback(async () => {
    try {
      const res = await buildingsApi.list();
      if (res.success && res.data) {
        setBuildings(res.data);
      }
    } catch {
      // Lỗi hiển thị ở loadRooms nếu mất kết nối
    }
  }, []);

  const loadRooms = React.useCallback(async () => {
    setLoading(true);
    try {
      const res = await roomsApi.list({
        buildingId: filterBuildingId || undefined,
        roomType: filterRoomType,
        status: filterStatus,
        search: searchKeyword,
        page,
        pageSize: 20,
      });

      if (res.success && res.data) {
        setRooms(res.data.items);
        setTotalCount(res.data.totalCount);
        setTotalPages(Math.max(1, res.data.totalPages));
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải danh sách phòng.");
      } else {
        toast.error("Không thể tải danh sách phòng.");
      }
    } finally {
      setLoading(false);
    }
  }, [filterBuildingId, filterRoomType, filterStatus, searchKeyword, page]);

  React.useEffect(() => {
    void loadBuildings();
  }, [loadBuildings]);

  React.useEffect(() => {
    void loadRooms();
  }, [loadRooms]);

  React.useEffect(() => {
    if (!formOpen || editingRoom) {
      return;
    }

    if (!watchedBuildingId || !Number.isInteger(watchedFloor) || watchedFloor < 1 || watchedFloor > 99) {
      setPreviewRoomCode("");
      return;
    }

    let cancelled = false;
    setLoadingPreviewCode(true);

    roomsApi
      .getNextCode(watchedBuildingId, watchedFloor)
      .then((res) => {
        if (!cancelled && res.success && res.data) {
          setPreviewRoomCode(res.data.nextRoomNumber);
        }
      })
      .catch(() => {
        if (!cancelled) {
          setPreviewRoomCode("");
        }
      })
      .finally(() => {
        if (!cancelled) {
          setLoadingPreviewCode(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [formOpen, editingRoom, watchedBuildingId, watchedFloor]);

  const openCreateDialog = () => {
    setEditingRoom(null);
    setPreviewRoomCode("");
    reset({
      buildingId: filterBuildingId || buildings[0]?.id || "",
      floor: 1,
      roomNumber: "",
      roomType: "DOUBLE",
      areaSquareMeters: 22,
      basePrice: 2500000,
      status: "EMPTY",
    });
    setFormOpen(true);
  };

  const openEditDialog = (room: RoomItem) => {
    setEditingRoom(room);
    setPreviewRoomCode(room.roomNumber);
    reset({
      buildingId: room.buildingId,
      floor: 1,
      roomNumber: room.roomNumber,
      roomType: room.roomType,
      areaSquareMeters: room.areaSquareMeters,
      basePrice: room.basePrice,
      status: room.status,
    });
    setFormOpen(true);
  };

  const onSubmitRoom = async (values: RoomFormValues) => {
    try {
      if (editingRoom) {
        const normalizedRoomNumber = values.roomNumber.trim().toUpperCase();
        if (!normalizedRoomNumber) {
          setError("roomNumber", { message: "Vui lòng nhập mã / số phòng." });
          return;
        }

        const res = await roomsApi.update(editingRoom.id, {
          buildingId: values.buildingId,
          roomNumber: normalizedRoomNumber,
          roomType: values.roomType,
          areaSquareMeters: values.areaSquareMeters,
          basePrice: values.basePrice,
          maxOccupants: CAPACITY_BY_TYPE[values.roomType],
          status: values.status,
        });
        if (res.success) {
          toast.success(`Đã cập nhật phòng ${normalizedRoomNumber}.`);
          setFormOpen(false);
          await loadRooms();
        }
      } else {
        const res = await roomsApi.create({
          buildingId: values.buildingId,
          floor: values.floor,
          roomType: values.roomType,
          areaSquareMeters: values.areaSquareMeters,
          basePrice: values.basePrice,
          maxOccupants: CAPACITY_BY_TYPE[values.roomType],
          status: values.status,
        });
        if (res.success) {
          const createdCode = res.data?.roomNumber || previewRoomCode;
          toast.success(`Đã thêm phòng ${createdCode} thành công.`);
          setFormOpen(false);
          await loadRooms();
        }
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể lưu thông tin phòng.");
      } else {
        toast.error("Không thể lưu thông tin phòng.");
      }
    }
  };

  const openStatusDialog = (room: RoomItem) => {
    setStatusRoom(room);
    setNextStatus(room.status === "OCCUPIED" ? "OCCUPIED" : room.status);
  };

  const handleConfirmStatus = async () => {
    if (!statusRoom) return;
    setUpdatingStatus(true);
    try {
      const res = await roomsApi.updateStatus(statusRoom.id, nextStatus);
      if (res.success) {
        toast.success(`Đã đổi trạng thái phòng ${statusRoom.roomNumber}.`);
        setStatusRoom(null);
        await loadRooms();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể đổi trạng thái phòng.");
      } else {
        toast.error("Không thể đổi trạng thái phòng.");
      }
    } finally {
      setUpdatingStatus(false);
    }
  };

  const handleConfirmDelete = async () => {
    if (!deletingRoom) return;
    setDeleting(true);
    try {
      const res = await roomsApi.remove(deletingRoom.id);
      if (res.success) {
        toast.success(`Đã xóa phòng ${deletingRoom.roomNumber}.`);
        setDeletingRoom(null);
        await loadRooms();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể xóa phòng này.");
      } else {
        toast.error("Không thể xóa phòng này.");
      }
    } finally {
      setDeleting(false);
    }
  };

  return (
    <AppShell title="Quản lý Danh mục Phòng trọ">
      <div className="space-y-6">
        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
          <h1 className="text-2xl font-bold tracking-tight text-foreground">
            Danh mục phòng trọ
          </h1>
          <div className="flex flex-wrap items-center gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => void loadRooms()}
              disabled={loading}
              className="min-h-[44px] gap-2"
            >
              <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
              Làm mới
            </Button>
            <Button
              type="button"
              onClick={openCreateDialog}
              disabled={buildings.length === 0}
              className="min-h-[44px] gap-2"
            >
              <Plus className="h-4 w-4" />
              Thêm Phòng
            </Button>
          </div>
        </div>

        {/* Filter Bar */}
        <Card className="border-border shadow-sm">
          <CardContent className="p-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
              <div className="relative">
                <Search className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                <Input
                  placeholder="Tìm mã phòng..."
                  value={searchKeyword}
                  onChange={(e) => {
                    setSearchKeyword(e.target.value);
                    setPage(1);
                  }}
                  className="pl-9 h-11"
                />
              </div>

              <select
                aria-label="Lọc theo dãy trọ"
                value={filterBuildingId}
                onChange={(e) => {
                  setFilterBuildingId(e.target.value);
                  setPage(1);
                }}
                className="flex h-11 w-full rounded-md border border-input bg-background px-3 py-2 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
              >
                <option value="">Tất cả các dãy</option>
                {buildings.map((b) => (
                  <option key={b.id} value={b.id}>
                    {b.name}
                  </option>
                ))}
              </select>

              <select
                aria-label="Lọc theo loại phòng"
                value={filterRoomType}
                onChange={(e) => {
                  setFilterRoomType(e.target.value as RoomTypeCode | "");
                  setPage(1);
                }}
                className="flex h-11 w-full rounded-md border border-input bg-background px-3 py-2 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
              >
                <option value="">Tất cả loại phòng</option>
                <option value="SINGLE">Phòng Đơn · 1 người</option>
                <option value="DOUBLE">Phòng Đôi · 2 người</option>
                <option value="FAMILY">Phòng Gia đình · 4 người</option>
              </select>

              <select
                aria-label="Lọc theo trạng thái"
                value={filterStatus}
                onChange={(e) => {
                  setFilterStatus(e.target.value as RoomStatusCode | "");
                  setPage(1);
                }}
                className="flex h-11 w-full rounded-md border border-input bg-background px-3 py-2 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
              >
                <option value="">Tất cả trạng thái</option>
                <option value="EMPTY">Trống</option>
                <option value="OCCUPIED">Đang thuê</option>
                <option value="DEPOSITED">Đặt cọc</option>
                <option value="MAINTENANCE">Đang sửa</option>
              </select>
            </div>
          </CardContent>
        </Card>

        {/* Room List */}
        <Card className="border-border shadow-sm">
          <CardHeader className="pb-3">
            <CardTitle className="text-base sm:text-lg tabular-nums">
              Danh sách phòng · {totalCount}
            </CardTitle>
          </CardHeader>

          <CardContent>
            {loading ? (
              <div className="py-12 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
                <Loader2 className="h-6 w-6 animate-spin text-primary" />
                Đang tải danh sách phòng...
              </div>
            ) : rooms.length === 0 ? (
              <div className="py-12 text-center space-y-3">
                <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-muted text-muted-foreground">
                  <BedDouble className="h-6 w-6" />
                </div>
                <div className="space-y-1">
                  <p className="text-sm font-semibold text-foreground">
                    Không tìm thấy phòng phù hợp
                  </p>
                  <p className="text-xs text-muted-foreground">
                    Thử thay đổi bộ lọc hoặc nhấn &ldquo;Thêm Phòng&rdquo; để khởi tạo phòng mới.
                  </p>
                </div>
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
                      {rooms.map((room) => (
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
                            <Badge variant={getStatusBadgeVariant(room.status)}>
                              {room.statusLabel}
                            </Badge>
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
                                aria-label={`Đổi trạng thái phòng ${room.roomNumber}`}
                                disabled={room.status === "OCCUPIED"}
                                onClick={() => openStatusDialog(room)}
                                className="h-9 w-9"
                              >
                                <ArrowLeftRight className="h-4 w-4" />
                              </Button>
                              <Button
                                type="button"
                                variant="ghost"
                                size="icon"
                                aria-label={`Chỉnh sửa phòng ${room.roomNumber}`}
                                onClick={() => openEditDialog(room)}
                                className="h-9 w-9"
                              >
                                <Pencil className="h-4 w-4" />
                              </Button>
                              <Button
                                type="button"
                                variant="ghost"
                                size="icon"
                                aria-label={`Xóa phòng ${room.roomNumber}`}
                                disabled={room.status === "OCCUPIED"}
                                onClick={() => setDeletingRoom(room)}
                                className="h-9 w-9 text-destructive hover:text-destructive hover:bg-destructive/10"
                              >
                                <Trash2 className="h-4 w-4" />
                              </Button>
                            </div>
                          </TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </div>

                {/* Mobile Cards (360px safe) */}
                <div className="space-y-3 md:hidden">
                  {rooms.map((room) => (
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
                        <Badge variant={getStatusBadgeVariant(room.status)}>
                          {room.statusLabel}
                        </Badge>
                      </div>

                      <div className="grid grid-cols-2 gap-2 text-xs">
                        <div>
                          <span className="text-muted-foreground">Loại phòng: </span>
                          <strong className="text-foreground">{room.roomTypeLabel}</strong>
                        </div>
                        <div className="tabular-nums">
                          <span className="text-muted-foreground">Sức chứa: </span>
                          <strong className="text-foreground">{room.maxOccupants} người</strong>
                        </div>
                        <div className="tabular-nums">
                          <span className="text-muted-foreground">Diện tích: </span>
                          <strong className="text-foreground">{room.areaSquareMeters} m&sup2;</strong>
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
                          disabled={room.status === "OCCUPIED"}
                          onClick={() => openStatusDialog(room)}
                          className="flex-1 min-h-[42px] gap-1.5 text-xs"
                        >
                          <ArrowLeftRight className="h-3.5 w-3.5" />
                          Trạng thái
                        </Button>
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          onClick={() => openEditDialog(room)}
                          className="flex-1 min-h-[42px] gap-1.5 text-xs"
                        >
                          <Pencil className="h-3.5 w-3.5" />
                          Sửa
                        </Button>
                        <Button
                          type="button"
                          variant="ghost"
                          size="icon"
                          disabled={room.status === "OCCUPIED"}
                          onClick={() => setDeletingRoom(room)}
                          className="h-[42px] w-[42px] text-destructive"
                        >
                          <Trash2 className="h-4 w-4" />
                        </Button>
                      </div>
                    </div>
                  ))}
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

        {/* Dialog Thêm / Sửa Phòng */}
        <Dialog open={formOpen} onOpenChange={setFormOpen}>
          <DialogContent className="max-w-lg max-h-[90vh] overflow-y-auto">
            <DialogHeader>
              <DialogTitle>
                {editingRoom ? `Chỉnh sửa phòng ${editingRoom.roomNumber}` : "Thêm phòng trọ"}
              </DialogTitle>
              <DialogDescription className="sr-only">Biểu mẫu phòng trọ</DialogDescription>
            </DialogHeader>

            <form onSubmit={handleSubmit(onSubmitRoom)} className="space-y-4 mt-2" noValidate>
              {editingRoom ? (
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <div className="space-y-1.5">
                    <label className="text-xs font-medium text-foreground">Dãy trọ</label>
                    <select
                      className="flex h-11 w-full rounded-md border border-input bg-background px-3 py-2 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                      {...register("buildingId")}
                    >
                      <option value="">-- Chọn dãy trọ --</option>
                      {buildings.map((b) => (
                        <option key={b.id} value={b.id}>
                          {b.name}
                        </option>
                      ))}
                    </select>
                    {errors.buildingId && (
                      <p className="text-xs text-destructive">{errors.buildingId.message}</p>
                    )}
                  </div>

                  <div className="space-y-1.5">
                    <label className="text-xs font-medium text-foreground">Mã / Số phòng</label>
                    <Input
                      placeholder="A101"
                      className="h-11 uppercase"
                      {...register("roomNumber")}
                    />
                    {errors.roomNumber && (
                      <p className="text-xs text-destructive">{errors.roomNumber.message}</p>
                    )}
                  </div>
                </div>
              ) : (
                <>
                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                    <div className="space-y-1.5">
                      <label className="text-xs font-medium text-foreground">Dãy trọ</label>
                      <select
                        className="flex h-11 w-full rounded-md border border-input bg-background px-3 py-2 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                        {...register("buildingId")}
                      >
                        <option value="">-- Chọn dãy trọ --</option>
                        {buildings.map((b) => (
                          <option key={b.id} value={b.id}>
                            {b.name}
                          </option>
                        ))}
                      </select>
                      {errors.buildingId && (
                        <p className="text-xs text-destructive">{errors.buildingId.message}</p>
                      )}
                    </div>

                    <div className="space-y-1.5">
                      <label className="text-xs font-medium text-foreground">Tầng</label>
                      <Input
                        type="number"
                        min="1"
                        max="99"
                        step="1"
                        className="h-11 tabular-nums"
                        {...register("floor", { valueAsNumber: true })}
                      />
                      {errors.floor && (
                        <p className="text-xs text-destructive">{errors.floor.message}</p>
                      )}
                    </div>
                  </div>

                  <div className="space-y-1.5">
                    <label className="text-xs font-medium text-foreground">Mã phòng</label>
                    <div className="relative">
                      <Input
                        value={
                          loadingPreviewCode
                            ? "Đang tạo mã..."
                            : previewRoomCode || "Chọn dãy trọ để tạo mã"
                        }
                        readOnly
                        disabled
                        className="h-11 bg-muted/60 font-semibold text-foreground tabular-nums uppercase pr-9"
                      />
                      {loadingPreviewCode && (
                        <Loader2 className="h-4 w-4 animate-spin text-muted-foreground absolute right-3 top-1/2 -translate-y-1/2" />
                      )}
                    </div>
                  </div>
                </>
              )}

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div className="space-y-1.5">
                  <label className="text-xs font-medium text-foreground">Loại phòng</label>
                  <select
                    className="flex h-11 w-full rounded-md border border-input bg-background px-3 py-2 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                    {...register("roomType")}
                  >
                    <option value="SINGLE">Phòng Đơn · 1 người</option>
                    <option value="DOUBLE">Phòng Đôi · 2 người</option>
                    <option value="FAMILY">Phòng Gia đình · 4 người</option>
                  </select>
                </div>

                <div className="space-y-1.5">
                  <label className="text-xs font-medium text-foreground">Sức chứa tối đa</label>
                  <Input
                    value={`${computedMaxOccupants} người`}
                    readOnly
                    disabled
                    className="h-11 bg-muted/60 text-muted-foreground tabular-nums"
                  />
                </div>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div className="space-y-1.5">
                  <label className="text-xs font-medium text-foreground">Diện tích · m&sup2;</label>
                  <Input
                    type="number"
                    step="0.5"
                    min="1"
                    className="h-11 tabular-nums"
                    {...register("areaSquareMeters", { valueAsNumber: true })}
                  />
                  {errors.areaSquareMeters && (
                    <p className="text-xs text-destructive">{errors.areaSquareMeters.message}</p>
                  )}
                </div>

                <div className="space-y-1.5">
                  <label className="text-xs font-medium text-foreground">Giá thuê tháng</label>
                  <Input
                    type="text"
                    inputMode="numeric"
                    placeholder="2.500.000"
                    className="h-11 tabular-nums"
                    value={formatVNDInput(watchedBasePrice)}
                    onChange={(e) => {
                      const parsed = parseVNDInput(e.target.value);
                      setValue("basePrice", Number.isFinite(parsed) ? parsed : 0, {
                        shouldValidate: true,
                        shouldDirty: true,
                      });
                    }}
                  />
                  {errors.basePrice && (
                    <p className="text-xs text-destructive">{errors.basePrice.message}</p>
                  )}
                </div>
              </div>

              <div className="space-y-1.5">
                <label className="text-xs font-medium text-foreground">Trạng thái phòng</label>
                {editingRoom?.status === "OCCUPIED" ? (
                  <Input
                    value="Đang thuê"
                    readOnly
                    disabled
                    className="h-11 bg-muted/60 text-muted-foreground"
                  />
                ) : (
                  <select
                    className="flex h-11 w-full rounded-md border border-input bg-background px-3 py-2 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                    {...register("status")}
                  >
                    <option value="EMPTY">Trống</option>
                    <option value="DEPOSITED">Đặt cọc</option>
                    <option value="MAINTENANCE">Đang sửa</option>
                  </select>
                )}
              </div>

              <DialogFooter className="gap-2 pt-2">
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setFormOpen(false)}
                  className="min-h-[44px]"
                >
                  Hủy
                </Button>
                <Button type="submit" disabled={isSubmitting} className="min-h-[44px] gap-2">
                  {isSubmitting && <Loader2 className="h-4 w-4 animate-spin" />}
                  {editingRoom ? "Lưu thay đổi" : "Tạo phòng"}
                </Button>
              </DialogFooter>
            </form>
          </DialogContent>
        </Dialog>

        {/* Dialog Đổi trạng thái nhanh */}
        <Dialog open={Boolean(statusRoom)} onOpenChange={(open) => !open && setStatusRoom(null)}>
          <DialogContent className="max-w-sm">
            <DialogHeader>
              <DialogTitle>Đổi trạng thái phòng {statusRoom?.roomNumber}</DialogTitle>
              <DialogDescription className="sr-only">Đổi trạng thái phòng</DialogDescription>
            </DialogHeader>

            <div className="my-3 space-y-2">
              {(
                [
                  { value: "EMPTY", label: "Trống" },
                  { value: "DEPOSITED", label: "Đặt cọc" },
                  { value: "MAINTENANCE", label: "Đang sửa" },
                ] as const
              ).map((option) => (
                <label
                  key={option.value}
                  className={`flex items-center gap-3 rounded-xl border p-3 cursor-pointer transition-colors ${
                    nextStatus === option.value
                      ? "border-primary bg-accent/60"
                      : "border-border hover:bg-muted/40"
                  }`}
                >
                  <input
                    type="radio"
                    name="room-status"
                    checked={nextStatus === option.value}
                    onChange={() => setNextStatus(option.value)}
                    className="h-4 w-4 accent-primary"
                  />
                  <span className="text-sm font-medium text-foreground">{option.label}</span>
                </label>
              ))}
            </div>

            <DialogFooter className="gap-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setStatusRoom(null)}
                className="min-h-[44px]"
              >
                Đóng
              </Button>
              <Button
                type="button"
                disabled={updatingStatus}
                onClick={() => void handleConfirmStatus()}
                className="min-h-[44px] gap-2"
              >
                {updatingStatus && <Loader2 className="h-4 w-4 animate-spin" />}
                Cập nhật
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>

        {/* Dialog Xác nhận Xóa Phòng */}
        <Dialog
          open={Boolean(deletingRoom)}
          onOpenChange={(open) => !open && setDeletingRoom(null)}
        >
          <DialogContent className="max-w-md">
            <DialogHeader>
              <DialogTitle>Xóa phòng {deletingRoom?.roomNumber}?</DialogTitle>
              <DialogDescription className="sr-only">Xác nhận xóa phòng</DialogDescription>
            </DialogHeader>
            <DialogFooter className="gap-2 mt-4">
              <Button
                type="button"
                variant="outline"
                onClick={() => setDeletingRoom(null)}
                className="min-h-[44px]"
              >
                Hủy
              </Button>
              <Button
                type="button"
                variant="destructive"
                disabled={deleting}
                onClick={() => void handleConfirmDelete()}
                className="min-h-[44px] gap-2"
              >
                {deleting && <Loader2 className="h-4 w-4 animate-spin" />}
                Xác nhận xóa
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      </div>
    </AppShell>
  );
}

export default function ManageRoomsPage() {
  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER"]}>
      <React.Suspense
        fallback={
          <div className="min-h-screen flex items-center justify-center bg-background">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
          </div>
        }
      >
        <ManageRoomsContent />
      </React.Suspense>
    </RoleGuard>
  );
}
