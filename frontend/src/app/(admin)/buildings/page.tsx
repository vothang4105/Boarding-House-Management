"use client";

import * as React from "react";
import Link from "next/link";
import axios from "axios";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { toast } from "sonner";
import {
  ArrowRight,
  Building2,
  Loader2,
  MapPin,
  Megaphone,
  Pencil,
  Plus,
  RefreshCw,
  Send,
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
import { buildingsApi, notificationsApi, usersApi } from "@/lib/api-client";
import { useAuth } from "@/providers/AuthProvider";
import type { ApiResponse, BuildingItem, ManagerAccount } from "@/types/api";

const buildingSchema = z.object({
  name: z
    .string()
    .trim()
    .min(1, "Vui lòng nhập tên dãy trọ.")
    .max(100, "Tên dãy trọ không vượt quá 100 ký tự."),
  address: z
    .string()
    .trim()
    .min(1, "Vui lòng nhập địa chỉ dãy trọ.")
    .max(255, "Địa chỉ không vượt quá 255 ký tự."),
  totalRooms: z
    .number({ message: "Vui lòng nhập số phòng hợp lệ." })
    .int("Số phòng phải là số nguyên.")
    .min(0, "Số phòng không được âm.")
    .max(500, "Số phòng không vượt quá 500."),
  managerId: z.string().optional(),
});

type BuildingFormValues = z.infer<typeof buildingSchema>;

function getInitials(name: string): string {
  const parts = name.trim().split(/\s+/);
  if (parts.length <= 1) return (parts[0] ?? "QL").slice(0, 2).toUpperCase();
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
}

function BuildingsContent() {
  const { user } = useAuth();
  const isOwner = user?.role === "OWNER";

  const [buildings, setBuildings] = React.useState<BuildingItem[]>([]);
  const [managers, setManagers] = React.useState<ManagerAccount[]>([]);
  const [loading, setLoading] = React.useState(true);

  const [formOpen, setFormOpen] = React.useState(false);
  const [editingBuilding, setEditingBuilding] = React.useState<BuildingItem | null>(null);
  const [deletingBuilding, setDeletingBuilding] = React.useState<BuildingItem | null>(null);
  const [deleting, setDeleting] = React.useState(false);

  const [broadcastOpen, setBroadcastOpen] = React.useState(false);
  const [broadcastBuildingId, setBroadcastBuildingId] = React.useState("");
  const [broadcastTitle, setBroadcastTitle] = React.useState("");
  const [broadcastContent, setBroadcastContent] = React.useState("");
  const [broadcastSendEmail, setBroadcastSendEmail] = React.useState(true);
  const [broadcasting, setBroadcasting] = React.useState(false);

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<BuildingFormValues>({
    resolver: zodResolver(buildingSchema),
    defaultValues: {
      name: "",
      address: "",
      totalRooms: 20,
      managerId: "",
    },
  });

  const loadData = React.useCallback(async () => {
    setLoading(true);
    try {
      const buildingsRes = await buildingsApi.list();
      if (buildingsRes.success && buildingsRes.data) {
        setBuildings(buildingsRes.data);
      }

      if (isOwner) {
        try {
          const managersRes = await usersApi.getManagers();
          if (managersRes.success && managersRes.data) {
            setManagers(managersRes.data.managers);
          }
        } catch {
          // Không chặn tải danh sách dãy nếu danh sách quản lý chưa sẵn sàng
        }
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải danh sách dãy trọ.");
      } else {
        toast.error("Không thể tải danh sách dãy trọ.");
      }
    } finally {
      setLoading(false);
    }
  }, [isOwner]);

  React.useEffect(() => {
    void loadData();
  }, [loadData]);

  const openCreateDialog = () => {
    setEditingBuilding(null);
    reset({
      name: "",
      address: "",
      totalRooms: 20,
      managerId: user?.id ?? "",
    });
    setFormOpen(true);
  };

  const openEditDialog = (building: BuildingItem) => {
    setEditingBuilding(building);
    reset({
      name: building.name,
      address: building.address,
      totalRooms: building.totalRooms,
      managerId: building.managerId,
    });
    setFormOpen(true);
  };

  const onSubmit = async (values: BuildingFormValues) => {
    try {
      const payload = {
        name: values.name.trim(),
        address: values.address.trim(),
        totalRooms: values.totalRooms,
        managerId: values.managerId || null,
      };

      if (editingBuilding) {
        const res = await buildingsApi.update(editingBuilding.id, payload);
        if (res.success) {
          toast.success("Cập nhật dãy trọ thành công.");
          setFormOpen(false);
          await loadData();
        }
      } else {
        const res = await buildingsApi.create(payload);
        if (res.success) {
          toast.success("Tạo dãy trọ mới thành công.");
          setFormOpen(false);
          await loadData();
        }
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể lưu thông tin dãy trọ.");
      } else {
        toast.error("Không thể lưu thông tin dãy trọ.");
      }
    }
  };

  const handleConfirmDelete = async () => {
    if (!deletingBuilding) return;
    setDeleting(true);
    try {
      const res = await buildingsApi.remove(deletingBuilding.id);
      if (res.success) {
        toast.success(`Đã xóa dãy "${deletingBuilding.name}".`);
        setDeletingBuilding(null);
        await loadData();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể xóa dãy trọ này.");
      } else {
        toast.error("Không thể xóa dãy trọ này.");
      }
    } finally {
      setDeleting(false);
    }
  };

  const openBroadcastDialog = (buildingId?: string) => {
    const targetId = buildingId || buildings[0]?.id || "";
    setBroadcastBuildingId(targetId);
    setBroadcastTitle("");
    setBroadcastContent("");
    setBroadcastSendEmail(true);
    setBroadcastOpen(true);
  };

  const handleBroadcastSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!broadcastBuildingId) {
      toast.error("Vui lòng chọn dãy trọ cần gửi thông báo.");
      return;
    }
    if (!broadcastTitle.trim()) {
      toast.error("Vui lòng nhập tiêu đề thông báo.");
      return;
    }
    if (!broadcastContent.trim()) {
      toast.error("Vui lòng nhập nội dung thông báo.");
      return;
    }

    setBroadcasting(true);
    try {
      const res = await notificationsApi.broadcast({
        buildingId: broadcastBuildingId,
        title: broadcastTitle.trim(),
        content: broadcastContent.trim(),
        sendEmail: broadcastSendEmail,
      });
      if (res.success && res.data) {
        const { recipientCount, emailSentCount, buildingName } = res.data;
        toast.success(
          broadcastSendEmail
            ? `Đã gửi thông báo tới ${recipientCount} khách thuê tại ${buildingName} · ${emailSentCount} email đã gửi.`
            : `Đã gửi thông báo tới ${recipientCount} khách thuê tại ${buildingName}.`
        );
        setBroadcastOpen(false);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể gửi thông báo chung.");
      } else {
        toast.error("Không thể gửi thông báo chung.");
      }
    } finally {
      setBroadcasting(false);
    }
  };

  const totalPlannedRooms = buildings.reduce((acc, b) => acc + b.totalRooms, 0);
  const totalOccupiedRooms = buildings.reduce((acc, b) => acc + b.occupiedRoomsCount, 0);
  const totalEmptyRooms = buildings.reduce((acc, b) => acc + b.emptyRoomsCount, 0);

  return (
    <AppShell title="Quản lý Dãy trọ">
      <div className="space-y-6">
        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
          <h1 className="text-2xl font-bold tracking-tight text-foreground">
            Dãy trọ
          </h1>
          <div className="flex flex-wrap items-center gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => void loadData()}
              disabled={loading}
              className="min-h-[44px] gap-2"
            >
              <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
              Làm mới
            </Button>
            {isOwner && (
              <>
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => openBroadcastDialog()}
                  disabled={buildings.length === 0}
                  className="min-h-[44px] gap-2"
                >
                  <Megaphone className="h-4 w-4 text-primary" />
                  Thông báo dãy
                </Button>
                <Button
                  type="button"
                  onClick={openCreateDialog}
                  className="min-h-[44px] gap-2"
                >
                  <Plus className="h-4 w-4" />
                  Thêm Dãy trọ
                </Button>
              </>
            )}
          </div>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <Card>
            <CardHeader className="p-4">
              <CardDescription className="text-xs">Tổng số dãy trọ</CardDescription>
              <CardTitle className="text-2xl font-bold text-foreground tabular-nums">
                {buildings.length} dãy
              </CardTitle>
            </CardHeader>
          </Card>

          <Card>
            <CardHeader className="p-4">
              <CardDescription className="text-xs">Phòng đang thuê</CardDescription>
              <CardTitle className="text-2xl font-bold text-sky-700 tabular-nums">
                {totalOccupiedRooms} phòng
              </CardTitle>
            </CardHeader>
          </Card>

          <Card>
            <CardHeader className="p-4">
              <CardDescription className="text-xs">Phòng trống</CardDescription>
              <CardTitle className="text-2xl font-bold text-emerald-700 tabular-nums">
                {totalEmptyRooms} phòng
              </CardTitle>
            </CardHeader>
          </Card>
        </div>

        {/* Building Cards Grid (khớp 12_owner_reports_buildings.png) */}
        {loading ? (
          <div className="py-16 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
            Đang tải danh sách dãy trọ...
          </div>
        ) : buildings.length === 0 ? (
          <Card className="border-dashed">
            <CardContent className="py-12 text-center space-y-3">
              <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-muted text-muted-foreground">
                <Building2 className="h-6 w-6" />
              </div>
              <div className="space-y-1">
                <p className="text-sm font-semibold text-foreground">
                  Chưa có dãy trọ nào
                </p>
                <p className="text-xs text-muted-foreground">
                  {isOwner
                    ? "Nhấn \"Thêm Dãy trọ\" để khởi tạo Dãy A, Dãy B, Dãy C và bắt đầu thêm phòng."
                    : "Bạn chưa được phân công phụ trách dãy trọ nào."}
                </p>
              </div>
            </CardContent>
          </Card>
        ) : (
          <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-4">
            {buildings.map((building) => {
              const capacityDenominator = Math.max(building.activeRoomsCount, building.totalRooms, 1);
              return (
                <Card
                  key={building.id}
                  className="border-border border-t-[3px] border-t-primary shadow-sm flex flex-col justify-between"
                >
                  <CardHeader className="pb-3 space-y-2">
                    <div className="flex items-start justify-between gap-2">
                      <div className="min-w-0">
                        <CardTitle className="text-base font-bold text-foreground truncate">
                          {building.name}
                        </CardTitle>
                        <CardDescription className="text-xs flex items-center gap-1 mt-1">
                          <MapPin className="h-3.5 w-3.5 shrink-0 text-muted-foreground" />
                          <span className="truncate">{building.address}</span>
                        </CardDescription>
                      </div>
                      <Badge variant="info" className="shrink-0 tabular-nums">
                        {building.occupiedRoomsCount}/{capacityDenominator} thuê
                      </Badge>
                    </div>
                  </CardHeader>

                  <CardContent className="space-y-4">
                    {/* Người phụ trách */}
                    <div className="flex items-center justify-between gap-3 rounded-xl border border-border bg-muted/40 px-3 py-2.5">
                      <div className="flex items-center gap-2.5 min-w-0">
                        <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-primary/15 text-primary text-xs font-bold">
                          {getInitials(building.managerName || "CT")}
                        </div>
                        <div className="min-w-0">
                          <p className="text-xs font-semibold text-foreground truncate">
                            {building.managerName || "Chủ trọ"}
                          </p>
                          <p className="text-[11px] text-muted-foreground truncate">
                            Phụ trách vận hành
                          </p>
                        </div>
                      </div>
                      <Badge variant="success" className="text-[10px]">
                        Hoạt động
                      </Badge>
                    </div>

                    {/* 4 Trạng thái phòng */}
                    <div className="grid grid-cols-4 gap-1.5 text-center">
                      <div className="rounded-lg bg-emerald-50 border border-emerald-200/80 py-1.5 px-1">
                        <div className="text-sm font-bold text-emerald-700 tabular-nums">
                          {building.emptyRoomsCount}
                        </div>
                        <div className="text-[10px] text-emerald-700">Trống</div>
                      </div>
                      <div className="rounded-lg bg-blue-50 border border-blue-200/80 py-1.5 px-1">
                        <div className="text-sm font-bold text-blue-700 tabular-nums">
                          {building.occupiedRoomsCount}
                        </div>
                        <div className="text-[10px] text-blue-700">Thuê</div>
                      </div>
                      <div className="rounded-lg bg-amber-50 border border-amber-200/80 py-1.5 px-1">
                        <div className="text-sm font-bold text-amber-700 tabular-nums">
                          {building.depositedRoomsCount}
                        </div>
                        <div className="text-[10px] text-amber-700">Cọc</div>
                      </div>
                      <div className="rounded-lg bg-rose-50 border border-rose-200/80 py-1.5 px-1">
                        <div className="text-sm font-bold text-rose-700 tabular-nums">
                          {building.maintenanceRoomsCount}
                        </div>
                        <div className="text-[10px] text-rose-700">Sửa</div>
                      </div>
                    </div>

                    {/* Thao tác */}
                    <div className="flex items-center gap-2 pt-2 border-t border-border">
                      <Link
                        href={`/manage-rooms?buildingId=${building.id}`}
                        className="flex-1"
                      >
                        <Button
                          type="button"
                          variant="outline"
                          className="w-full min-h-[42px] gap-1.5 text-xs"
                        >
                          <span>Danh sách phòng ({building.activeRoomsCount})</span>
                          <ArrowRight className="h-3.5 w-3.5" />
                        </Button>
                      </Link>
                      {isOwner && (
                        <>
                          <Button
                            type="button"
                            variant="ghost"
                            size="icon"
                            aria-label={`Gửi thông báo ${building.name}`}
                            onClick={() => openBroadcastDialog(building.id)}
                            className="h-[42px] w-[42px] shrink-0 text-primary hover:text-primary hover:bg-primary/10"
                          >
                            <Megaphone className="h-4 w-4" />
                          </Button>
                          <Button
                            type="button"
                            variant="ghost"
                            size="icon"
                            aria-label={`Chỉnh sửa ${building.name}`}
                            onClick={() => openEditDialog(building)}
                            className="h-[42px] w-[42px] shrink-0"
                          >
                            <Pencil className="h-4 w-4" />
                          </Button>
                          <Button
                            type="button"
                            variant="ghost"
                            size="icon"
                            aria-label={`Xóa ${building.name}`}
                            onClick={() => setDeletingBuilding(building)}
                            className="h-[42px] w-[42px] shrink-0 text-destructive hover:text-destructive hover:bg-destructive/10"
                          >
                            <Trash2 className="h-4 w-4" />
                          </Button>
                        </>
                      )}
                    </div>
                  </CardContent>
                </Card>
              );
            })}
          </div>
        )}

        {/* Dialog Thêm / Sửa Dãy trọ */}
        <Dialog open={formOpen} onOpenChange={setFormOpen}>
          <DialogContent className="max-w-lg">
            <DialogHeader>
              <DialogTitle>
                {editingBuilding ? "Chỉnh sửa dãy trọ" : "Thêm dãy trọ"}
              </DialogTitle>
              <DialogDescription className="sr-only">Biểu mẫu dãy trọ</DialogDescription>
            </DialogHeader>

            <form onSubmit={handleSubmit(onSubmit)} className="space-y-4 mt-2" noValidate>
              <div className="space-y-1.5">
                <label className="text-xs font-medium text-foreground">Tên dãy trọ</label>
                <Input
                  placeholder="Dãy A - Khu ĐHQG"
                  className="h-11"
                  {...register("name")}
                />
                {errors.name && (
                  <p className="text-xs text-destructive">{errors.name.message}</p>
                )}
              </div>

              <div className="space-y-1.5">
                <label className="text-xs font-medium text-foreground">Địa chỉ</label>
                <Input
                  placeholder="Số 12 Đường số 6, Khu phố 6, P. Linh Trung, TP. Thủ Đức"
                  className="h-11"
                  {...register("address")}
                />
                {errors.address && (
                  <p className="text-xs text-destructive">{errors.address.message}</p>
                )}
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div className="space-y-1.5">
                  <label className="text-xs font-medium text-foreground">
                    Số phòng quy hoạch
                  </label>
                  <Input
                    type="number"
                    min={0}
                    max={500}
                    className="h-11 tabular-nums"
                    {...register("totalRooms", { valueAsNumber: true })}
                  />
                  {errors.totalRooms && (
                    <p className="text-xs text-destructive">{errors.totalRooms.message}</p>
                  )}
                </div>

                <div className="space-y-1.5">
                  <label className="text-xs font-medium text-foreground">
                    Người phụ trách
                  </label>
                  <select
                    className="flex h-11 w-full rounded-md border border-input bg-background px-3 py-2 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                    {...register("managerId")}
                  >
                    {user && (
                      <option value={user.id}>
                        {user.fullName} · Chủ trọ
                      </option>
                    )}
                    {managers.map((m) => (
                      <option key={m.id} value={m.id}>
                        {m.fullName} · Quản lý
                      </option>
                    ))}
                  </select>
                </div>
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
                  {editingBuilding ? "Lưu thay đổi" : "Tạo dãy trọ"}
                </Button>
              </DialogFooter>
            </form>
          </DialogContent>
        </Dialog>

        {/* Dialog Gửi Thông báo chung theo Dãy trọ */}
        <Dialog open={broadcastOpen} onOpenChange={setBroadcastOpen}>
          <DialogContent className="max-w-lg">
            <DialogHeader>
              <DialogTitle className="flex items-center gap-2">
                <Megaphone className="h-5 w-5 text-primary" />
                Gửi thông báo chung theo dãy
              </DialogTitle>
              <DialogDescription className="sr-only">
                Gửi thông báo In-app và Email tới toàn bộ khách thuê đang ở trong dãy
              </DialogDescription>
            </DialogHeader>

            <form onSubmit={(e) => void handleBroadcastSubmit(e)} className="space-y-4 mt-2" noValidate>
              <div className="space-y-1.5">
                <label className="text-xs font-medium text-foreground">Dãy trọ</label>
                <select
                  value={broadcastBuildingId}
                  onChange={(e) => setBroadcastBuildingId(e.target.value)}
                  className="flex h-11 w-full rounded-md border border-input bg-background px-3 py-2 text-sm text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                >
                  {buildings.map((b) => (
                    <option key={b.id} value={b.id}>
                      {b.name} · {b.occupiedRoomsCount} phòng đang thuê
                    </option>
                  ))}
                </select>
              </div>

              <div className="space-y-1.5">
                <label className="text-xs font-medium text-foreground">Tiêu đề thông báo</label>
                <Input
                  value={broadcastTitle}
                  onChange={(e) => setBroadcastTitle(e.target.value)}
                  maxLength={200}
                  placeholder="Ví dụ: Lịch vệ sinh bể nước định kỳ"
                  className="h-11"
                />
              </div>

              <div className="space-y-1.5">
                <label className="text-xs font-medium text-foreground">Nội dung</label>
                <textarea
                  rows={4}
                  value={broadcastContent}
                  onChange={(e) => setBroadcastContent(e.target.value)}
                  maxLength={2000}
                  placeholder="Nhập nội dung thông báo gửi tới toàn bộ khách đang thuê trong dãy..."
                  className="flex w-full rounded-md border border-input bg-background px-3 py-2.5 text-sm text-foreground placeholder:text-muted-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring resize-y"
                />
              </div>

              <label className="flex items-center gap-2.5 text-sm text-foreground cursor-pointer select-none">
                <input
                  type="checkbox"
                  checked={broadcastSendEmail}
                  onChange={(e) => setBroadcastSendEmail(e.target.checked)}
                  className="h-4 w-4 rounded border-input accent-primary"
                />
                <span>Gửi kèm email tới khách thuê</span>
              </label>

              <DialogFooter className="gap-2 pt-2">
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setBroadcastOpen(false)}
                  className="min-h-[44px]"
                >
                  Hủy
                </Button>
                <Button
                  type="submit"
                  disabled={broadcasting}
                  className="min-h-[44px] gap-2"
                >
                  {broadcasting ? (
                    <Loader2 className="h-4 w-4 animate-spin" />
                  ) : (
                    <Send className="h-4 w-4" />
                  )}
                  Gửi thông báo
                </Button>
              </DialogFooter>
            </form>
          </DialogContent>
        </Dialog>

        {/* Dialog Xác nhận Xóa Dãy trọ */}
        <Dialog
          open={Boolean(deletingBuilding)}
          onOpenChange={(open) => !open && setDeletingBuilding(null)}
        >
          <DialogContent className="max-w-md">
            <DialogHeader>
              <DialogTitle>Xóa {deletingBuilding?.name}?</DialogTitle>
              <DialogDescription className="sr-only">Xác nhận xóa dãy trọ</DialogDescription>
            </DialogHeader>
            <DialogFooter className="gap-2 mt-4">
              <Button
                type="button"
                variant="outline"
                onClick={() => setDeletingBuilding(null)}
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

export default function BuildingsPage() {
  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER"]}>
      <BuildingsContent />
    </RoleGuard>
  );
}
