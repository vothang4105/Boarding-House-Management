"use client";

import * as React from "react";
import axios from "axios";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { toast } from "sonner";
import { Loader2 } from "lucide-react";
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
import { roomsApi } from "@/lib/api-client";
import { formatVNDInput, parseVNDInput } from "@/lib/formatters";
import type {
  ApiResponse,
  BuildingItem,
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
  roomNumber: z.string().trim().max(20, "Mã phòng không vượt quá 20 ký tự."),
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

export interface RoomEditableTarget {
  id: string;
  buildingId: string;
  roomNumber: string;
  roomType: RoomTypeCode;
  areaSquareMeters: number;
  basePrice: number;
  status: RoomStatusCode;
}

interface RoomCrudDialogsProps {
  buildings: BuildingItem[];
  defaultBuildingId?: string;
  formOpen: boolean;
  onFormOpenChange: (open: boolean) => void;
  editingRoom: RoomEditableTarget | null;
  statusRoom: RoomEditableTarget | null;
  onCloseStatusDialog: () => void;
  deletingRoom: RoomEditableTarget | null;
  onCloseDeleteDialog: () => void;
  onSaved: (roomId?: string) => void | Promise<void>;
  onDeleted: (roomId: string) => void | Promise<void>;
}

export function RoomCrudDialogs({
  buildings,
  defaultBuildingId = "",
  formOpen,
  onFormOpenChange,
  editingRoom,
  statusRoom,
  onCloseStatusDialog,
  deletingRoom,
  onCloseDeleteDialog,
  onSaved,
  onDeleted,
}: RoomCrudDialogsProps) {
  const [previewRoomCode, setPreviewRoomCode] = React.useState("");
  const [loadingPreviewCode, setLoadingPreviewCode] = React.useState(false);
  const [nextStatus, setNextStatus] = React.useState<RoomStatusCode>("EMPTY");
  const [updatingStatus, setUpdatingStatus] = React.useState(false);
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
      buildingId: defaultBuildingId || buildings[0]?.id || "",
      floor: 1,
      roomNumber: "",
      roomType: "DOUBLE",
      areaSquareMeters: 22,
      basePrice: 2500000,
      status: "EMPTY",
    },
  });

  const watchedRoomType = watch("roomType");
  const watchedBuildingId = watch("buildingId");
  const watchedFloor = watch("floor");
  const watchedBasePrice = watch("basePrice");
  const computedMaxOccupants = CAPACITY_BY_TYPE[watchedRoomType] ?? 1;

  React.useEffect(() => {
    if (!formOpen) return;
    if (editingRoom) {
      setPreviewRoomCode(editingRoom.roomNumber);
      reset({
        buildingId: editingRoom.buildingId,
        floor: 1,
        roomNumber: editingRoom.roomNumber,
        roomType: editingRoom.roomType,
        areaSquareMeters: editingRoom.areaSquareMeters,
        basePrice: editingRoom.basePrice,
        status: editingRoom.status,
      });
    } else {
      setPreviewRoomCode("");
      reset({
        buildingId: defaultBuildingId || buildings[0]?.id || "",
        floor: 1,
        roomNumber: "",
        roomType: "DOUBLE",
        areaSquareMeters: 22,
        basePrice: 2500000,
        status: "EMPTY",
      });
    }
  }, [formOpen, editingRoom, defaultBuildingId, buildings, reset]);

  React.useEffect(() => {
    if (!formOpen || editingRoom) return;
    if (
      !watchedBuildingId ||
      !Number.isInteger(watchedFloor) ||
      watchedFloor < 1 ||
      watchedFloor > 99
    ) {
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
        if (!cancelled) setPreviewRoomCode("");
      })
      .finally(() => {
        if (!cancelled) setLoadingPreviewCode(false);
      });

    return () => {
      cancelled = true;
    };
  }, [formOpen, editingRoom, watchedBuildingId, watchedFloor]);

  React.useEffect(() => {
    if (statusRoom) {
      setNextStatus(statusRoom.status === "OCCUPIED" ? "OCCUPIED" : statusRoom.status);
    }
  }, [statusRoom]);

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
          onFormOpenChange(false);
          await onSaved(editingRoom.id);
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
          onFormOpenChange(false);
          await onSaved(res.data?.id);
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

  const handleConfirmStatus = async () => {
    if (!statusRoom) return;
    setUpdatingStatus(true);
    try {
      const res = await roomsApi.updateStatus(statusRoom.id, nextStatus);
      if (res.success) {
        toast.success(`Đã đổi trạng thái phòng ${statusRoom.roomNumber}.`);
        const updatedId = statusRoom.id;
        onCloseStatusDialog();
        await onSaved(updatedId);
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
        const deletedId = deletingRoom.id;
        toast.success(`Đã xóa phòng ${deletingRoom.roomNumber}.`);
        onCloseDeleteDialog();
        await onDeleted(deletedId);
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
    <>
      {/* Dialog Thêm / Sửa Phòng */}
      <Dialog open={formOpen} onOpenChange={onFormOpenChange}>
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
                  <option value="MAINTENANCE">Bảo trì</option>
                </select>
              )}
            </div>

            <DialogFooter className="gap-2 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => onFormOpenChange(false)}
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
      <Dialog open={Boolean(statusRoom)} onOpenChange={(open) => !open && onCloseStatusDialog()}>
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
                { value: "MAINTENANCE", label: "Bảo trì" },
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
              onClick={onCloseStatusDialog}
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
        onOpenChange={(open) => !open && onCloseDeleteDialog()}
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
              onClick={onCloseDeleteDialog}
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
    </>
  );
}
