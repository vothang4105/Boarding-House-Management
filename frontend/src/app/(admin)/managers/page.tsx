"use client";

import * as React from "react";
import axios from "axios";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { toast } from "sonner";
import {
  Building2,
  Loader2,
  Mail,
  Phone,
  Plus,
  RefreshCw,
  Settings2,
  UserCheck,
  Users,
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
import { usersApi } from "@/lib/api-client";
import type { ApiResponse, BuildingSummary, ManagerAccount } from "@/types/api";

const createManagerSchema = z.object({
  fullName: z.string().trim().min(1, "Vui lòng nhập họ và tên quản lý."),
  email: z
    .string()
    .trim()
    .min(1, "Vui lòng nhập địa chỉ email.")
    .email("Địa chỉ email không đúng định dạng."),
  phoneNumber: z
    .string()
    .trim()
    .regex(/^0\d{9,10}$/, "Số điện thoại phải bắt đầu bằng số 0 và có 10–11 chữ số."),
  initialPassword: z
    .string()
    .min(8, "Mật khẩu khởi tạo phải có ít nhất 8 ký tự."),
});

type CreateManagerFormValues = z.infer<typeof createManagerSchema>;

function ManagersContent() {
  const [managers, setManagers] = React.useState<ManagerAccount[]>([]);
  const [buildings, setBuildings] = React.useState<BuildingSummary[]>([]);
  const [loading, setLoading] = React.useState(true);

  // Dialog Tạo Quản lý mới
  const [createOpen, setCreateOpen] = React.useState(false);
  const [selectedCreateBuildings, setSelectedCreateBuildings] = React.useState<string[]>([]);

  // Dialog Điều chỉnh dãy phụ trách
  const [assignManager, setAssignManager] = React.useState<ManagerAccount | null>(null);
  const [selectedAssignBuildings, setSelectedAssignBuildings] = React.useState<string[]>([]);
  const [savingAssignment, setSavingAssignment] = React.useState(false);

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<CreateManagerFormValues>({
    resolver: zodResolver(createManagerSchema),
    defaultValues: {
      fullName: "",
      email: "",
      phoneNumber: "",
      initialPassword: "",
    },
  });

  const fetchManagers = React.useCallback(async () => {
    setLoading(true);
    try {
      const response = await usersApi.getManagers();
      if (response.success && response.data) {
        setManagers(response.data.managers);
        setBuildings(response.data.availableBuildings);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải danh sách quản lý.");
      } else {
        toast.error("Không thể tải danh sách quản lý.");
      }
    } finally {
      setLoading(false);
    }
  }, []);

  React.useEffect(() => {
    void fetchManagers();
  }, [fetchManagers]);

  const toggleSelection = (list: string[], id: string, setter: (next: string[]) => void) => {
    if (list.includes(id)) {
      setter(list.filter((item) => item !== id));
    } else {
      setter([...list, id]);
    }
  };

  const onCreateManager = async (values: CreateManagerFormValues) => {
    try {
      const response = await usersApi.createManager({
        fullName: values.fullName.trim(),
        email: values.email.trim(),
        phoneNumber: values.phoneNumber.trim(),
        initialPassword: values.initialPassword,
        buildingIds: selectedCreateBuildings,
      });

      if (response.success) {
        toast.success("Tạo tài khoản quản lý và phân công dãy thành công.");
        setCreateOpen(false);
        reset();
        setSelectedCreateBuildings([]);
        await fetchManagers();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tạo tài khoản quản lý.");
      } else {
        toast.error("Không thể tạo tài khoản quản lý.");
      }
    }
  };

  const openAssignDialog = (manager: ManagerAccount) => {
    setAssignManager(manager);
    setSelectedAssignBuildings(manager.assignedBuildings.map((b) => b.id));
  };

  const handleSaveBuildings = async () => {
    if (!assignManager) return;
    setSavingAssignment(true);
    try {
      const response = await usersApi.updateManagerBuildings(assignManager.id, {
        buildingIds: selectedAssignBuildings,
      });
      if (response.success) {
        toast.success(`Đã cập nhật dãy phụ trách cho ${assignManager.fullName}.`);
        setAssignManager(null);
        await fetchManagers();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể cập nhật dãy phụ trách.");
      } else {
        toast.error("Không thể cập nhật dãy phụ trách.");
      }
    } finally {
      setSavingAssignment(false);
    }
  };

  return (
    <AppShell title="Quản lý Tài khoản Quản lý Dãy">
      <div className="space-y-6">
        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
          <div>
            <h1 className="text-2xl font-bold tracking-tight text-foreground">
              Quản lý tài khoản nhân sự
            </h1>
            <p className="text-sm text-muted-foreground mt-1">
              Tạo tài khoản quản lý và phân công phạm vi dãy trọ phụ trách độc lập
            </p>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => void fetchManagers()}
              disabled={loading}
              className="min-h-[44px] gap-2"
            >
              <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
              Làm mới
            </Button>
            <Button
              type="button"
              onClick={() => {
                reset();
                setSelectedCreateBuildings([]);
                setCreateOpen(true);
              }}
              className="min-h-[44px] gap-2"
            >
              <Plus className="h-4 w-4" />
              Thêm Quản lý
            </Button>
          </div>
        </div>

        {/* Thống kê gọn */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <Card>
            <CardHeader className="p-4 pb-2">
              <CardDescription className="text-xs">Tổng tài khoản Quản lý</CardDescription>
              <CardTitle className="text-2xl font-bold text-foreground tabular-nums">
                {managers.length}
              </CardTitle>
            </CardHeader>
            <CardContent className="p-4 pt-0 text-xs text-muted-foreground flex items-center gap-1.5">
              <Users className="h-3.5 w-3.5 text-primary" />
              Phân quyền cô lập theo từng dãy
            </CardContent>
          </Card>

          <Card>
            <CardHeader className="p-4 pb-2">
              <CardDescription className="text-xs">Đang hoạt động</CardDescription>
              <CardTitle className="text-2xl font-bold text-emerald-700 tabular-nums">
                {managers.filter((m) => m.isActive).length}
              </CardTitle>
            </CardHeader>
            <CardContent className="p-4 pt-0 text-xs text-muted-foreground flex items-center gap-1.5">
              <UserCheck className="h-3.5 w-3.5 text-emerald-600" />
              Tài khoản đang kích hoạt
            </CardContent>
          </Card>

          <Card>
            <CardHeader className="p-4 pb-2">
              <CardDescription className="text-xs">Số dãy trọ trong hệ thống</CardDescription>
              <CardTitle className="text-2xl font-bold text-primary tabular-nums">
                {buildings.length}
              </CardTitle>
            </CardHeader>
            <CardContent className="p-4 pt-0 text-xs text-muted-foreground flex items-center gap-1.5">
              <Building2 className="h-3.5 w-3.5 text-primary" />
              Sẵn sàng phân công quản lý
            </CardContent>
          </Card>
        </div>

        {/* Danh sách Manager */}
        <Card className="border-border shadow-sm">
          <CardHeader>
            <CardTitle className="text-base sm:text-lg">Danh sách Quản lý dãy</CardTitle>
            <CardDescription>
              Mỗi quản lý chỉ nhìn thấy phòng, hợp đồng, điện nước và hóa đơn của dãy được phân công.
            </CardDescription>
          </CardHeader>
          <CardContent>
            {loading ? (
              <div className="py-12 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
                <Loader2 className="h-6 w-6 animate-spin text-primary" />
                Đang tải danh sách quản lý...
              </div>
            ) : managers.length === 0 ? (
              <div className="py-10 text-center space-y-3">
                <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-muted text-muted-foreground">
                  <Users className="h-6 w-6" />
                </div>
                <div className="space-y-1">
                  <p className="text-sm font-semibold text-foreground">
                    Chưa có tài khoản quản lý nào
                  </p>
                  <p className="text-xs text-muted-foreground">
                    Nhấn &ldquo;Thêm Quản lý&rdquo; để tạo tài khoản và phân công dãy trọ phụ trách.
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
                        <TableHead>Họ và tên</TableHead>
                        <TableHead>Liên hệ</TableHead>
                        <TableHead>Dãy đang phụ trách</TableHead>
                        <TableHead>Trạng thái</TableHead>
                        <TableHead className="text-right">Thao tác</TableHead>
                      </TableRow>
                    </TableHeader>
                    <TableBody>
                      {managers.map((manager) => (
                        <TableRow key={manager.id}>
                          <TableCell className="font-semibold text-foreground">
                            {manager.fullName}
                          </TableCell>
                          <TableCell>
                            <div className="text-xs text-foreground">{manager.email}</div>
                            <div className="text-xs text-muted-foreground tabular-nums">
                              {manager.phoneNumber}
                            </div>
                          </TableCell>
                          <TableCell>
                            {manager.assignedBuildings.length > 0 ? (
                              <div className="flex flex-wrap gap-1.5">
                                {manager.assignedBuildings.map((b) => (
                                  <Badge key={b.id} variant="info">
                                    {b.name}
                                  </Badge>
                                ))}
                              </div>
                            ) : (
                              <span className="text-xs text-muted-foreground italic">
                                Chưa phân dãy
                              </span>
                            )}
                          </TableCell>
                          <TableCell>
                            <Badge variant={manager.isActive ? "success" : "secondary"}>
                              {manager.isActive ? "Đang hoạt động" : "Tạm khóa"}
                            </Badge>
                          </TableCell>
                          <TableCell className="text-right">
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              onClick={() => openAssignDialog(manager)}
                              className="min-h-[36px] gap-1.5"
                            >
                              <Settings2 className="h-3.5 w-3.5" />
                              Phân dãy
                            </Button>
                          </TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </div>

                {/* Mobile Cards (360px safe) */}
                <div className="space-y-3 md:hidden">
                  {managers.map((manager) => (
                    <div
                      key={manager.id}
                      className="rounded-xl border border-border bg-background/60 p-4 space-y-3"
                    >
                      <div className="flex items-start justify-between gap-2">
                        <div className="min-w-0">
                          <div className="font-semibold text-sm text-foreground truncate">
                            {manager.fullName}
                          </div>
                          <div className="mt-1 space-y-0.5 text-xs text-muted-foreground">
                            <div className="flex items-center gap-1.5 truncate">
                              <Mail className="h-3 w-3 shrink-0" />
                              <span className="truncate">{manager.email}</span>
                            </div>
                            <div className="flex items-center gap-1.5 tabular-nums">
                              <Phone className="h-3 w-3 shrink-0" />
                              <span>{manager.phoneNumber}</span>
                            </div>
                          </div>
                        </div>
                        <Badge variant={manager.isActive ? "success" : "secondary"}>
                          {manager.isActive ? "Hoạt động" : "Tạm khóa"}
                        </Badge>
                      </div>

                      <div className="flex flex-wrap gap-1.5">
                        {manager.assignedBuildings.length > 0 ? (
                          manager.assignedBuildings.map((b) => (
                            <Badge key={b.id} variant="info">
                              {b.name}
                            </Badge>
                          ))
                        ) : (
                          <span className="text-xs text-muted-foreground italic">
                            Chưa phân công dãy trọ
                          </span>
                        )}
                      </div>

                      <Button
                        type="button"
                        variant="outline"
                        onClick={() => openAssignDialog(manager)}
                        className="w-full min-h-[44px] gap-2"
                      >
                        <Settings2 className="h-4 w-4" />
                        Điều chỉnh dãy phụ trách
                      </Button>
                    </div>
                  ))}
                </div>
              </>
            )}
          </CardContent>
        </Card>

        {/* Dialog Tạo Quản lý mới */}
        <Dialog open={createOpen} onOpenChange={setCreateOpen}>
          <DialogContent className="max-w-lg max-h-[90vh] overflow-y-auto">
            <DialogHeader>
              <DialogTitle>Thêm tài khoản Quản lý dãy</DialogTitle>
              <DialogDescription>
                Cấp tài khoản đăng nhập cho quản lý mới và chọn các dãy trọ được phép phụ trách.
              </DialogDescription>
            </DialogHeader>

            <form onSubmit={handleSubmit(onCreateManager)} className="space-y-4 mt-2" noValidate>
              <div className="space-y-1.5">
                <label className="text-xs font-medium text-foreground">Họ và tên</label>
                <Input
                  placeholder="Trần Quốc Bảo"
                  className="h-11"
                  {...register("fullName")}
                />
                {errors.fullName && (
                  <p className="text-xs text-destructive">{errors.fullName.message}</p>
                )}
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div className="space-y-1.5">
                  <label className="text-xs font-medium text-foreground">Email đăng nhập</label>
                  <Input
                    type="email"
                    placeholder="bao.manager@mbhms.vn"
                    className="h-11"
                    {...register("email")}
                  />
                  {errors.email && (
                    <p className="text-xs text-destructive">{errors.email.message}</p>
                  )}
                </div>

                <div className="space-y-1.5">
                  <label className="text-xs font-medium text-foreground">Số điện thoại</label>
                  <Input
                    type="tel"
                    placeholder="0912345678"
                    className="h-11"
                    {...register("phoneNumber")}
                  />
                  {errors.phoneNumber && (
                    <p className="text-xs text-destructive">{errors.phoneNumber.message}</p>
                  )}
                </div>
              </div>

              <div className="space-y-1.5">
                <label className="text-xs font-medium text-foreground">Mật khẩu khởi tạo</label>
                <Input
                  type="password"
                  placeholder="Ít nhất 8 ký tự"
                  className="h-11"
                  {...register("initialPassword")}
                />
                {errors.initialPassword && (
                  <p className="text-xs text-destructive">{errors.initialPassword.message}</p>
                )}
              </div>

              <div className="space-y-2">
                <label className="text-xs font-medium text-foreground">
                  Phân công dãy trọ phụ trách
                </label>
                {buildings.length === 0 ? (
                  <p className="text-xs text-muted-foreground rounded-lg border border-dashed border-border p-3">
                    Chưa có dãy trọ nào trong hệ thống. Bạn có thể tạo dãy ở bước tiếp theo và phân công lại sau.
                  </p>
                ) : (
                  <div className="space-y-2 max-h-44 overflow-y-auto rounded-xl border border-border p-3 bg-muted/30">
                    {buildings.map((building) => {
                      const checked = selectedCreateBuildings.includes(building.id);
                      return (
                        <label
                          key={building.id}
                          className="flex items-start gap-2.5 cursor-pointer rounded-lg p-2 hover:bg-card transition-colors"
                        >
                          <input
                            type="checkbox"
                            checked={checked}
                            onChange={() =>
                              toggleSelection(
                                selectedCreateBuildings,
                                building.id,
                                setSelectedCreateBuildings
                              )
                            }
                            className="mt-0.5 h-4 w-4 accent-primary"
                          />
                          <div className="min-w-0 flex-1">
                            <div className="text-sm font-medium text-foreground">
                              {building.name}
                            </div>
                            <div className="text-xs text-muted-foreground truncate">
                              {building.totalRooms} phòng · Hiện do {building.managerName || "Chủ trọ"} phụ trách
                            </div>
                          </div>
                        </label>
                      );
                    })}
                  </div>
                )}
              </div>

              <DialogFooter className="gap-2 pt-2">
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => setCreateOpen(false)}
                  className="min-h-[44px]"
                >
                  Hủy
                </Button>
                <Button type="submit" disabled={isSubmitting} className="min-h-[44px] gap-2">
                  {isSubmitting && <Loader2 className="h-4 w-4 animate-spin" />}
                  Tạo tài khoản
                </Button>
              </DialogFooter>
            </form>
          </DialogContent>
        </Dialog>

        {/* Dialog Điều chỉnh dãy phụ trách */}
        <Dialog open={Boolean(assignManager)} onOpenChange={(open) => !open && setAssignManager(null)}>
          <DialogContent className="max-w-md">
            <DialogHeader>
              <DialogTitle>Phân công dãy phụ trách</DialogTitle>
              <DialogDescription>
                Chọn các dãy trọ do <strong>{assignManager?.fullName}</strong> trực tiếp quản lý. Dãy bỏ chọn sẽ tự động chuyển về Chủ trọ phụ trách.
              </DialogDescription>
            </DialogHeader>

            <div className="space-y-2 my-3 max-h-60 overflow-y-auto">
              {buildings.length === 0 ? (
                <p className="text-xs text-muted-foreground italic py-3">
                  Hiện chưa có dãy trọ nào trong hệ thống.
                </p>
              ) : (
                buildings.map((building) => {
                  const checked = selectedAssignBuildings.includes(building.id);
                  return (
                    <label
                      key={building.id}
                      className="flex items-start gap-2.5 cursor-pointer rounded-xl border border-border p-3 hover:bg-muted/40 transition-colors"
                    >
                      <input
                        type="checkbox"
                        checked={checked}
                        onChange={() =>
                          toggleSelection(
                            selectedAssignBuildings,
                            building.id,
                            setSelectedAssignBuildings
                          )
                        }
                        className="mt-0.5 h-4 w-4 accent-primary"
                      />
                      <div className="min-w-0 flex-1">
                        <div className="text-sm font-medium text-foreground">
                          {building.name}
                        </div>
                        <div className="text-xs text-muted-foreground">
                          {building.totalRooms} phòng · {building.address}
                        </div>
                      </div>
                    </label>
                  );
                })
              )}
            </div>

            <DialogFooter className="gap-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setAssignManager(null)}
                className="min-h-[44px]"
              >
                Đóng
              </Button>
              <Button
                type="button"
                onClick={() => void handleSaveBuildings()}
                disabled={savingAssignment}
                className="min-h-[44px] gap-2"
              >
                {savingAssignment && <Loader2 className="h-4 w-4 animate-spin" />}
                Lưu phân công
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      </div>
    </AppShell>
  );
}

export default function ManagersPage() {
  return (
    <RoleGuard allowedRoles={["OWNER"]}>
      <ManagersContent />
    </RoleGuard>
  );
}
