"use client";

import * as React from "react";
import axios from "axios";
import { toast } from "sonner";
import {
  AlertTriangle,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  CreditCard,
  Eye,
  IdCard,
  Loader2,
  Mail,
  Pencil,
  Phone,
  Plus,
  RefreshCw,
  Search,
  ShieldCheck,
  Upload,
  UserPlus,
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
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  buildingsApi,
  resolveMediaUrl,
  tenantsApi,
  usersApi,
} from "@/lib/api-client";
import type {
  ApiResponse,
  BuildingItem,
  CreateTenantRequest,
  PagedResponse,
  TenantConflictErrorData,
  TenantListItem,
} from "@/types/api";

const MAX_ID_CARD_BYTES = 5 * 1024 * 1024;
const ALLOWED_MIME_TYPES = ["image/jpeg", "image/jpg", "image/png", "image/webp"];
const CITIZEN_ID_REGEX = /^\d{12}$/;
const VIETNAM_PHONE_REGEX = /^(0|\+84)\d{9}$/;

interface TenantFormState {
  fullName: string;
  identityNumber: string;
  phoneNumber: string;
  email: string;
  dateOfBirth: string;
  permanentAddress: string;
}

const EMPTY_FORM: TenantFormState = {
  fullName: "",
  identityNumber: "",
  phoneNumber: "",
  email: "",
  dateOfBirth: "",
  permanentAddress: "",
};

function formatShortDate(isoDate?: string | null): string {
  if (!isoDate) return "—";
  const parts = isoDate.split("-");
  if (parts.length !== 3) return isoDate;
  return `${parts[2]}/${parts[1]}/${parts[0]}`;
}

function getIdCardBadge(tenant: TenantListItem) {
  if (tenant.hasIdCardFront && tenant.hasIdCardBack) {
    return { variant: "success" as const, label: "Đủ 2 mặt" };
  }
  if (tenant.hasIdCardFront || tenant.hasIdCardBack) {
    return { variant: "warning" as const, label: "Thiếu 1 mặt" };
  }
  return { variant: "outline" as const, label: "Chưa tải ảnh" };
}

function getAccountBadge(tenant: TenantListItem) {
  if (tenant.hasUserAccount && tenant.isUserActive) {
    return { variant: "success" as const, label: "Đã kích hoạt" };
  }
  if (tenant.hasUserAccount) {
    return { variant: "info" as const, label: "Chờ kích hoạt" };
  }
  return { variant: "outline" as const, label: "Chưa cấp" };
}

function TenantsContent() {
  const [pagedData, setPagedData] = React.useState<PagedResponse<TenantListItem> | null>(null);
  const [buildings, setBuildings] = React.useState<BuildingItem[]>([]);
  const [loading, setLoading] = React.useState(true);

  // Bộ lọc & phân trang
  const [searchInput, setSearchInput] = React.useState("");
  const [debouncedSearch, setDebouncedSearch] = React.useState("");
  const [selectedBuildingId, setSelectedBuildingId] = React.useState("");
  const [accountFilter, setAccountFilter] = React.useState<"all" | "has" | "none">("all");
  const [page, setPage] = React.useState(1);
  const pageSize = 20;

  // Dialog Thêm / Sửa hồ sơ
  const [formOpen, setFormOpen] = React.useState(false);
  const [editingTenantId, setEditingTenantId] = React.useState<string | null>(null);
  const [form, setForm] = React.useState<TenantFormState>(EMPTY_FORM);
  const [submittingForm, setSubmittingForm] = React.useState(false);
  const [conflictDuplicate, setConflictDuplicate] = React.useState<{
    message: string;
    existingTenantId?: string;
    existingTenantName?: string;
  } | null>(null);

  // Dialog Tải ảnh CCCD 2 mặt
  const [idCardModalOpen, setIdCardModalOpen] = React.useState(false);
  const [idCardTarget, setIdCardTarget] = React.useState<TenantListItem | null>(null);
  const [frontFile, setFrontFile] = React.useState<File | null>(null);
  const [backFile, setBackFile] = React.useState<File | null>(null);
  const [frontPreviewUrl, setFrontPreviewUrl] = React.useState<string | null>(null);
  const [backPreviewUrl, setBackPreviewUrl] = React.useState<string | null>(null);
  const [uploadingIdCard, setUploadingIdCard] = React.useState(false);

  // Xem ảnh CCCD trực tiếp bằng Signed URL qua FilePreviewModal
  const [loadingSignedUrlsId, setLoadingSignedUrlsId] = React.useState<string | null>(null);
  const [previewOpen, setPreviewOpen] = React.useState(false);
  const [previewFiles, setPreviewFiles] = React.useState<PreviewFileItem[]>([]);

  // Dialog Cấp tài khoản Khách thuê (kích hoạt qua Email)
  const [provisionOpen, setProvisionOpen] = React.useState(false);
  const [provisionTarget, setProvisionTarget] = React.useState<TenantListItem | null>(null);
  const [provisionEmail, setProvisionEmail] = React.useState("");
  const [provisioning, setProvisioning] = React.useState(false);

  // Debounce từ khóa tìm kiếm
  React.useEffect(() => {
    const timer = window.setTimeout(() => {
      setDebouncedSearch(searchInput);
      setPage(1);
    }, 300);
    return () => window.clearTimeout(timer);
  }, [searchInput]);

  // Giải phóng blob URL khi đổi ảnh preview local
  React.useEffect(() => {
    if (!frontFile) {
      setFrontPreviewUrl(null);
      return;
    }
    const url = URL.createObjectURL(frontFile);
    setFrontPreviewUrl(url);
    return () => URL.revokeObjectURL(url);
  }, [frontFile]);

  React.useEffect(() => {
    if (!backFile) {
      setBackPreviewUrl(null);
      return;
    }
    const url = URL.createObjectURL(backFile);
    setBackPreviewUrl(url);
    return () => URL.revokeObjectURL(url);
  }, [backFile]);

  // Nạp danh sách dãy cho bộ lọc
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
        // Bỏ qua lỗi phụ khi nạp danh sách dãy lọc
      });
    return () => {
      active = false;
    };
  }, []);

  const loadTenants = React.useCallback(async () => {
    setLoading(true);
    try {
      const hasUserAccount =
        accountFilter === "all" ? null : accountFilter === "has";

      const res = await tenantsApi.list({
        search: debouncedSearch,
        buildingId: selectedBuildingId || undefined,
        hasUserAccount,
        page,
        pageSize,
      });

      if (res.success && res.data) {
        setPagedData(res.data);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể tải danh sách khách thuê.");
      } else {
        toast.error("Không thể tải danh sách khách thuê.");
      }
    } finally {
      setLoading(false);
    }
  }, [debouncedSearch, selectedBuildingId, accountFilter, page]);

  React.useEffect(() => {
    void loadTenants();
  }, [loadTenants]);

  const openCreateModal = () => {
    setEditingTenantId(null);
    setForm(EMPTY_FORM);
    setConflictDuplicate(null);
    setFormOpen(true);
  };

  const openEditModal = (tenant: TenantListItem) => {
    setEditingTenantId(tenant.id);
    setForm({
      fullName: tenant.fullName,
      identityNumber: tenant.identityNumber,
      phoneNumber: tenant.phoneNumber,
      email: tenant.email ?? "",
      dateOfBirth: tenant.dateOfBirth ?? "",
      permanentAddress: tenant.permanentAddress ?? "",
    });
    setConflictDuplicate(null);
    setFormOpen(true);
  };

  const handleOpenExistingTenantFromConflict = async (existingId: string) => {
    try {
      const res = await tenantsApi.getById(existingId);
      if (res.success && res.data) {
        openEditModal(res.data);
        toast.info(`Đã mở hồ sơ sẵn có của ${res.data.fullName}.`);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể mở hồ sơ khách thuê này.");
      } else {
        toast.error("Không thể mở hồ sơ khách thuê này.");
      }
    }
  };

  const handleSubmitForm = async (event: React.FormEvent) => {
    event.preventDefault();
    setConflictDuplicate(null);

    const trimmedName = form.fullName.trim();
    const trimmedId = form.identityNumber.trim();
    const trimmedPhone = form.phoneNumber.trim();
    const trimmedEmail = form.email.trim();

    if (trimmedName.length < 2) {
      toast.error("Vui lòng nhập họ và tên khách thuê (tối thiểu 2 ký tự).");
      return;
    }

    if (!CITIZEN_ID_REGEX.test(trimmedId)) {
      toast.error("Số CCCD phải gồm đúng 12 chữ số.");
      return;
    }

    if (!VIETNAM_PHONE_REGEX.test(trimmedPhone)) {
      toast.error("Số điện thoại không đúng chuẩn Việt Nam (10 số bắt đầu bằng 0 hoặc +84).");
      return;
    }

    const payload: CreateTenantRequest = {
      fullName: trimmedName,
      identityNumber: trimmedId,
      phoneNumber: trimmedPhone,
      email: trimmedEmail || null,
      dateOfBirth: form.dateOfBirth || null,
      permanentAddress: form.permanentAddress.trim() || null,
    };

    setSubmittingForm(true);
    try {
      if (editingTenantId) {
        const res = await tenantsApi.update(editingTenantId, payload);
        if (res.success) {
          toast.success("Đã cập nhật hồ sơ khách thuê.");
          setFormOpen(false);
          await loadTenants();
        }
      } else {
        const res = await tenantsApi.create(payload);
        if (res.success) {
          toast.success("Đã tạo hồ sơ khách thuê mới.");
          setFormOpen(false);
          await loadTenants();
        }
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        const status = error.response?.status;
        const msg = error.response?.data?.message || "Không thể lưu hồ sơ khách thuê.";

        if (status === 409) {
          const errData = error.response?.data?.errors as TenantConflictErrorData | undefined;
          setConflictDuplicate({
            message: msg,
            existingTenantId: errData?.existingTenantId,
            existingTenantName: errData?.existingTenantName,
          });
          toast.error(msg);
        } else {
          toast.error(msg);
        }
      } else {
        toast.error("Không thể lưu hồ sơ khách thuê.");
      }
    } finally {
      setSubmittingForm(false);
    }
  };

  const openIdCardUploadModal = (tenant: TenantListItem) => {
    setIdCardTarget(tenant);
    setFrontFile(null);
    setBackFile(null);
    setIdCardModalOpen(true);
  };

  const validateSelectedFile = (file: File | null, sideLabel: string): File | null => {
    if (!file) return null;
    if (!ALLOWED_MIME_TYPES.includes(file.type)) {
      toast.error(`Ảnh CCCD ${sideLabel} chỉ chấp nhận định dạng JPG, PNG hoặc WEBP.`);
      return null;
    }
    if (file.size > MAX_ID_CARD_BYTES) {
      toast.error(`Ảnh CCCD ${sideLabel} vượt quá giới hạn tối đa 5MB.`);
      return null;
    }
    return file;
  };

  const handleUploadIdCard = async () => {
    if (!idCardTarget) return;
    if (!frontFile && !backFile) {
      toast.error("Vui lòng chọn ít nhất một ảnh mặt trước hoặc mặt sau CCCD.");
      return;
    }

    setUploadingIdCard(true);
    try {
      const res = await tenantsApi.uploadIdCard(idCardTarget.id, frontFile, backFile);
      if (res.success) {
        toast.success(`Đã lưu bảo mật ảnh CCCD cho ${idCardTarget.fullName}.`);
        setIdCardModalOpen(false);
        await loadTenants();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Tải ảnh CCCD thất bại.");
      } else {
        toast.error("Tải ảnh CCCD thất bại.");
      }
    } finally {
      setUploadingIdCard(false);
    }
  };

  const handleViewIdCard = async (tenant: TenantListItem) => {
    if (!tenant.hasIdCardFront && !tenant.hasIdCardBack) {
      toast.info("Khách thuê này chưa có ảnh CCCD. Hãy tải ảnh lên trước.");
      openIdCardUploadModal(tenant);
      return;
    }

    setLoadingSignedUrlsId(tenant.id);
    try {
      const res = await tenantsApi.getIdCardUrls(tenant.id);
      if (res.success && res.data) {
        const items: PreviewFileItem[] = [];
        if (res.data.frontSignedUrl) {
          items.push({
            id: `${tenant.id}-front`,
            url: resolveMediaUrl(res.data.frontSignedUrl),
            title: `CCCD Mặt trước — ${tenant.fullName} (Liên kết bảo mật hiệu lực 15 phút)`,
            type: "image",
          });
        }
        if (res.data.backSignedUrl) {
          items.push({
            id: `${tenant.id}-back`,
            url: resolveMediaUrl(res.data.backSignedUrl),
            title: `CCCD Mặt sau — ${tenant.fullName} (Liên kết bảo mật hiệu lực 15 phút)`,
            type: "image",
          });
        }

        if (items.length === 0) {
          toast.error("Không có đường dẫn ảnh CCCD hợp lệ.");
          return;
        }

        setPreviewFiles(items);
        setPreviewOpen(true);
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể mở ảnh CCCD bảo mật.");
      } else {
        toast.error("Không thể mở ảnh CCCD bảo mật.");
      }
    } finally {
      setLoadingSignedUrlsId(null);
    }
  };

  const openProvisionModal = (tenant: TenantListItem) => {
    setProvisionTarget(tenant);
    setProvisionEmail(tenant.email ?? "");
    setProvisionOpen(true);
  };

  const handleProvisionAccount = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!provisionTarget) return;

    const email = provisionEmail.trim();
    if (!email || !email.includes("@")) {
      toast.error("Vui lòng nhập địa chỉ email hợp lệ để gửi liên kết kích hoạt.");
      return;
    }

    setProvisioning(true);
    try {
      const res = await usersApi.provisionTenantAccount({
        tenantId: provisionTarget.id,
        email,
      });
      if (res.success) {
        toast.success(
          res.data?.activationEmailSent
            ? `Đã cấp tài khoản và gửi email kích hoạt tới ${email}.`
            : "Đã tạo tài khoản khách thuê thành công."
        );
        setProvisionOpen(false);
        await loadTenants();
      }
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        toast.error(error.response?.data?.message || "Không thể cấp tài khoản khách thuê.");
      } else {
        toast.error("Không thể cấp tài khoản khách thuê.");
      }
    } finally {
      setProvisioning(false);
    }
  };

  const items = pagedData?.items ?? [];
  const totalCount = pagedData?.totalCount ?? 0;
  const fullIdCardCount = items.filter((t) => t.hasIdCardFront && t.hasIdCardBack).length;
  const accountCount = items.filter((t) => t.hasUserAccount).length;

  return (
    <AppShell title="Quản lý Khách thuê">
      <div className="space-y-5">
        {/* Header */}
        <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <div>
            <h1 className="text-2xl font-bold tracking-tight text-foreground">
              Hồ sơ Khách thuê
            </h1>
            <p className="text-sm text-muted-foreground mt-0.5">
              Lưu trữ thông tin cư dân, kiểm tra số CCCD 12 số duy nhất và xem ảnh CCCD bảo mật trực tiếp
            </p>
          </div>
          <div className="flex items-center gap-2">
            <Button
              type="button"
              variant="outline"
              size="icon"
              aria-label="Làm mới danh sách"
              onClick={() => void loadTenants()}
              disabled={loading}
              className="h-11 w-11"
            >
              <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
            </Button>
            <Button type="button" onClick={openCreateModal} className="min-h-[44px] gap-1.5">
              <Plus className="h-4 w-4" />
              Thêm khách thuê
            </Button>
          </div>
        </div>

        {/* Thống kê nhanh */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-primary/10 text-primary shrink-0">
              <Users className="h-5 w-5" />
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Tổng hồ sơ khớp bộ lọc</div>
              <div className="text-xl font-bold tabular-nums">{totalCount}</div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-emerald-500/10 text-emerald-600 shrink-0">
              <CreditCard className="h-5 w-5" />
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Đủ ảnh CCCD 2 mặt (trang này)</div>
              <div className="text-xl font-bold tabular-nums">
                {fullIdCardCount}/{items.length}
              </div>
            </div>
          </div>

          <div className="rounded-xl border border-border bg-card p-4 flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-sky-500/10 text-sky-600 shrink-0">
              <ShieldCheck className="h-5 w-5" />
            </div>
            <div>
              <div className="text-xs text-muted-foreground">Đã cấp tài khoản (trang này)</div>
              <div className="text-xl font-bold tabular-nums">
                {accountCount}/{items.length}
              </div>
            </div>
          </div>
        </div>

        {/* Thanh tìm kiếm & lọc */}
        <div className="rounded-xl border border-border bg-card p-3 flex flex-col lg:flex-row lg:items-center gap-3">
          <div className="relative flex-1">
            <Search className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
            <Input
              value={searchInput}
              onChange={(e) => setSearchInput(e.target.value)}
              placeholder="Tìm theo họ tên, số CCCD 12 số, SĐT hoặc email..."
              className="pl-9 h-10 text-sm"
            />
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <select
              aria-label="Lọc theo dãy trọ"
              value={selectedBuildingId}
              onChange={(e) => {
                setSelectedBuildingId(e.target.value);
                setPage(1);
              }}
              className="h-10 rounded-lg border border-input bg-background px-3 text-xs font-medium text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
            >
              <option value="">Tất cả dãy trọ</option>
              {buildings.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.name}
                </option>
              ))}
            </select>

            <div className="inline-flex items-center rounded-lg border border-border bg-background p-0.5">
              {(
                [
                  { id: "all", label: "Tất cả" },
                  { id: "has", label: "Có tài khoản" },
                  { id: "none", label: "Chưa cấp" },
                ] as const
              ).map((opt) => (
                <button
                  key={opt.id}
                  type="button"
                  onClick={() => {
                    setAccountFilter(opt.id);
                    setPage(1);
                  }}
                  className={`rounded-md px-2.5 py-1.5 text-xs font-medium transition-colors min-h-[34px] ${
                    accountFilter === opt.id
                      ? "bg-primary text-primary-foreground"
                      : "text-muted-foreground hover:text-foreground"
                  }`}
                >
                  {opt.label}
                </button>
              ))}
            </div>
          </div>
        </div>

        {/* Nội dung danh sách */}
        {loading ? (
          <div className="rounded-xl border border-border bg-card py-16 flex flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
            Đang tải danh sách khách thuê...
          </div>
        ) : items.length === 0 ? (
          <div className="rounded-xl border border-dashed border-border bg-card py-14 text-center space-y-3 px-4">
            <IdCard className="h-9 w-9 mx-auto text-muted-foreground/70" />
            <div>
              <p className="text-sm font-semibold text-foreground">Chưa có hồ sơ khách thuê nào</p>
              <p className="text-xs text-muted-foreground mt-1">
                Nhấn &ldquo;Thêm khách thuê&rdquo; để tạo hồ sơ mới hoặc thay đổi từ khóa tìm kiếm.
              </p>
            </div>
            <Button type="button" onClick={openCreateModal} size="sm" className="gap-1.5 min-h-[40px]">
              <Plus className="h-4 w-4" />
              Thêm khách thuê đầu tiên
            </Button>
          </div>
        ) : (
          <>
            {/* Desktop Table */}
            <div className="hidden md:block rounded-xl border border-border bg-card overflow-hidden">
              <div className="overflow-x-auto">
                <table className="w-full text-sm">
                  <thead>
                    <tr className="border-b border-border bg-muted/40 text-left text-xs font-semibold text-muted-foreground">
                      <th className="px-4 py-3">Khách thuê &amp; Liên hệ</th>
                      <th className="px-4 py-3">Số CCCD</th>
                      <th className="px-4 py-3">Phòng hiện tại</th>
                      <th className="px-4 py-3">Ảnh CCCD</th>
                      <th className="px-4 py-3">Tài khoản</th>
                      <th className="px-4 py-3 text-right">Thao tác</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {items.map((tenant) => {
                      const idBadge = getIdCardBadge(tenant);
                      const accBadge = getAccountBadge(tenant);
                      const isOpeningUrls = loadingSignedUrlsId === tenant.id;

                      return (
                        <tr key={tenant.id} className="hover:bg-muted/25 transition-colors">
                          <td className="px-4 py-3.5">
                            <div className="font-semibold text-foreground">{tenant.fullName}</div>
                            <div className="mt-0.5 flex flex-wrap items-center gap-x-3 gap-y-0.5 text-xs text-muted-foreground">
                              <span className="inline-flex items-center gap-1 tabular-nums">
                                <Phone className="h-3 w-3" />
                                {tenant.phoneNumber}
                              </span>
                              {tenant.email && (
                                <span className="inline-flex items-center gap-1 truncate max-w-[200px]">
                                  <Mail className="h-3 w-3 shrink-0" />
                                  {tenant.email}
                                </span>
                              )}
                            </div>
                          </td>

                          <td className="px-4 py-3.5">
                            <div className="font-mono text-xs font-semibold tracking-wide text-foreground tabular-nums">
                              {tenant.identityNumber}
                            </div>
                            {tenant.dateOfBirth && (
                              <div className="text-[11px] text-muted-foreground mt-0.5 tabular-nums">
                                NS: {formatShortDate(tenant.dateOfBirth)}
                              </div>
                            )}
                          </td>

                          <td className="px-4 py-3.5">
                            {tenant.activeRoomNumber ? (
                              <div>
                                <Badge variant="info">Phòng {tenant.activeRoomNumber}</Badge>
                                <div className="text-[11px] text-muted-foreground mt-0.5">
                                  {tenant.activeBuildingName}
                                </div>
                              </div>
                            ) : (
                              <span className="text-xs text-muted-foreground">Chưa gắn phòng</span>
                            )}
                          </td>

                          <td className="px-4 py-3.5">
                            <Badge variant={idBadge.variant}>{idBadge.label}</Badge>
                          </td>

                          <td className="px-4 py-3.5">
                            <Badge variant={accBadge.variant}>{accBadge.label}</Badge>
                          </td>

                          <td className="px-4 py-3.5">
                            <div className="flex items-center justify-end gap-1.5">
                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                disabled={isOpeningUrls}
                                onClick={() => void handleViewIdCard(tenant)}
                                className="h-8 gap-1 text-xs"
                                title="Xem ảnh CCCD bảo mật trực tiếp"
                              >
                                {isOpeningUrls ? (
                                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                                ) : (
                                  <Eye className="h-3.5 w-3.5" />
                                )}
                                Xem CCCD
                              </Button>

                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                onClick={() => openIdCardUploadModal(tenant)}
                                className="h-8 gap-1 text-xs"
                                title="Tải lên hoặc cập nhật ảnh CCCD 2 mặt"
                              >
                                <Upload className="h-3.5 w-3.5" />
                                Ảnh
                              </Button>

                              {!tenant.hasUserAccount && (
                                <Button
                                  type="button"
                                  variant="outline"
                                  size="sm"
                                  onClick={() => openProvisionModal(tenant)}
                                  className="h-8 gap-1 text-xs"
                                  title="Cấp tài khoản và gửi email kích hoạt"
                                >
                                  <UserPlus className="h-3.5 w-3.5" />
                                  Cấp TK
                                </Button>
                              )}

                              <Button
                                type="button"
                                variant="ghost"
                                size="icon"
                                aria-label={`Chỉnh sửa hồ sơ ${tenant.fullName}`}
                                onClick={() => openEditModal(tenant)}
                                className="h-8 w-8"
                              >
                                <Pencil className="h-3.5 w-3.5" />
                              </Button>
                            </div>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            </div>

            {/* Mobile Card List (360px+) */}
            <div className="md:hidden space-y-3">
              {items.map((tenant) => {
                const idBadge = getIdCardBadge(tenant);
                const accBadge = getAccountBadge(tenant);
                const isOpeningUrls = loadingSignedUrlsId === tenant.id;

                return (
                  <div
                    key={tenant.id}
                    className="rounded-xl border border-border bg-card p-4 space-y-3"
                  >
                    <div className="flex items-start justify-between gap-2">
                      <div className="min-w-0">
                        <h3 className="font-bold text-base text-foreground truncate">
                          {tenant.fullName}
                        </h3>
                        <p className="font-mono text-xs text-muted-foreground tabular-nums mt-0.5">
                          CCCD: {tenant.identityNumber}
                        </p>
                      </div>
                      <Badge variant={idBadge.variant}>{idBadge.label}</Badge>
                    </div>

                    <div className="grid grid-cols-1 gap-1 text-xs text-muted-foreground">
                      <div className="flex items-center gap-1.5 tabular-nums">
                        <Phone className="h-3.5 w-3.5 shrink-0" />
                        <span>{tenant.phoneNumber}</span>
                      </div>
                      {tenant.email && (
                        <div className="flex items-center gap-1.5 truncate">
                          <Mail className="h-3.5 w-3.5 shrink-0" />
                          <span className="truncate">{tenant.email}</span>
                        </div>
                      )}
                    </div>

                    <div className="flex flex-wrap items-center gap-2 pt-1">
                      {tenant.activeRoomNumber ? (
                        <Badge variant="info">
                          Phòng {tenant.activeRoomNumber} · {tenant.activeBuildingName}
                        </Badge>
                      ) : (
                        <Badge variant="outline">Chưa gắn phòng</Badge>
                      )}
                      <Badge variant={accBadge.variant}>{accBadge.label}</Badge>
                    </div>

                    <div className="grid grid-cols-2 gap-2 pt-2 border-t border-border">
                      <Button
                        type="button"
                        variant="outline"
                        disabled={isOpeningUrls}
                        onClick={() => void handleViewIdCard(tenant)}
                        className="min-h-[44px] gap-1.5 text-xs"
                      >
                        {isOpeningUrls ? (
                          <Loader2 className="h-3.5 w-3.5 animate-spin" />
                        ) : (
                          <Eye className="h-3.5 w-3.5" />
                        )}
                        Xem CCCD
                      </Button>

                      <Button
                        type="button"
                        variant="outline"
                        onClick={() => openIdCardUploadModal(tenant)}
                        className="min-h-[44px] gap-1.5 text-xs"
                      >
                        <Upload className="h-3.5 w-3.5" />
                        Tải ảnh CCCD
                      </Button>

                      <Button
                        type="button"
                        variant="outline"
                        onClick={() => openEditModal(tenant)}
                        className="min-h-[44px] gap-1.5 text-xs"
                      >
                        <Pencil className="h-3.5 w-3.5" />
                        Sửa hồ sơ
                      </Button>

                      {!tenant.hasUserAccount && (
                        <Button
                          type="button"
                          variant="default"
                          onClick={() => openProvisionModal(tenant)}
                          className="min-h-[44px] gap-1.5 text-xs"
                        >
                          <UserPlus className="h-3.5 w-3.5" />
                          Cấp tài khoản
                        </Button>
                      )}
                    </div>
                  </div>
                );
              })}
            </div>

            {/* Phân trang */}
            {pagedData && pagedData.totalPages > 1 && (
              <div className="flex items-center justify-between gap-2 pt-1">
                <span className="text-xs text-muted-foreground tabular-nums">
                  Trang {pagedData.pageNumber} / {pagedData.totalPages} ({pagedData.totalCount} hồ sơ)
                </span>
                <div className="flex items-center gap-2">
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={!pagedData.hasPreviousPage}
                    onClick={() => setPage((p) => Math.max(1, p - 1))}
                    className="min-h-[38px] gap-1 text-xs"
                  >
                    <ChevronLeft className="h-4 w-4" />
                    Trước
                  </Button>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={!pagedData.hasNextPage}
                    onClick={() => setPage((p) => p + 1)}
                    className="min-h-[38px] gap-1 text-xs"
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

      {/* Dialog Thêm / Sửa Hồ sơ Khách thuê */}
      <Dialog open={formOpen} onOpenChange={setFormOpen}>
        <DialogContent className="sm:max-w-lg max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>
              {editingTenantId ? "Cập nhật hồ sơ khách thuê" : "Thêm hồ sơ khách thuê mới"}
            </DialogTitle>
            <DialogDescription>
              Số CCCD gồm đúng 12 chữ số và là duy nhất trên toàn hệ thống để tránh tạo trùng hồ sơ.
            </DialogDescription>
          </DialogHeader>

          {conflictDuplicate && (
            <div className="rounded-xl border border-amber-300 bg-amber-50 p-3.5 text-xs text-amber-950 space-y-2">
              <div className="flex items-start gap-2">
                <AlertTriangle className="h-4 w-4 text-amber-600 shrink-0 mt-0.5" />
                <div className="space-y-1">
                  <p className="font-semibold">Phát hiện số CCCD đã tồn tại</p>
                  <p>{conflictDuplicate.message}</p>
                </div>
              </div>
              {conflictDuplicate.existingTenantId && (
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() =>
                    void handleOpenExistingTenantFromConflict(conflictDuplicate.existingTenantId!)
                  }
                  className="bg-white border-amber-400 text-amber-950 hover:bg-amber-100 h-9 text-xs"
                >
                  Mở hồ sơ sẵn có ({conflictDuplicate.existingTenantName || "Xem hồ sơ"})
                </Button>
              )}
            </div>
          )}

          <form onSubmit={handleSubmitForm} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
              <div className="space-y-1.5 sm:col-span-2">
                <label htmlFor="tenant-full-name" className="text-sm font-medium text-foreground">Họ và tên *</label>
                <Input
                  id="tenant-full-name"
                  required
                  value={form.fullName}
                  onChange={(e) => setForm((prev) => ({ ...prev, fullName: e.target.value }))}
                  placeholder="Ví dụ: Nguyễn Văn Minh"
                />
              </div>

              <div className="space-y-1.5">
                <div className="flex items-center justify-between">
                  <label htmlFor="tenant-cccd" className="text-sm font-medium text-foreground">Số CCCD (12 số) *</label>
                  <span
                    className={`text-[11px] tabular-nums font-medium ${
                      CITIZEN_ID_REGEX.test(form.identityNumber.trim())
                        ? "text-emerald-600"
                        : "text-muted-foreground"
                    }`}
                  >
                    {form.identityNumber.trim().length}/12
                  </span>
                </div>
                <Input
                  id="tenant-cccd"
                  required
                  inputMode="numeric"
                  maxLength={12}
                  value={form.identityNumber}
                  onChange={(e) =>
                    setForm((prev) => ({
                      ...prev,
                      identityNumber: e.target.value.replace(/\D/g, "").slice(0, 12),
                    }))
                  }
                  placeholder="079204001234"
                  className="font-mono tabular-nums"
                />
              </div>

              <div className="space-y-1.5">
                <label htmlFor="tenant-phone" className="text-sm font-medium text-foreground">Số điện thoại *</label>
                <Input
                  id="tenant-phone"
                  required
                  inputMode="tel"
                  value={form.phoneNumber}
                  onChange={(e) => setForm((prev) => ({ ...prev, phoneNumber: e.target.value }))}
                  placeholder="0987654321"
                  className="tabular-nums"
                />
              </div>

              <div className="space-y-1.5">
                <label htmlFor="tenant-email" className="text-sm font-medium text-foreground">Email liên hệ</label>
                <Input
                  id="tenant-email"
                  type="email"
                  value={form.email}
                  onChange={(e) => setForm((prev) => ({ ...prev, email: e.target.value }))}
                  placeholder="minh.nguyen@email.com"
                />
              </div>

              <div className="space-y-1.5">
                <label htmlFor="tenant-dob" className="text-sm font-medium text-foreground">Ngày sinh</label>
                <Input
                  id="tenant-dob"
                  type="date"
                  value={form.dateOfBirth}
                  onChange={(e) => setForm((prev) => ({ ...prev, dateOfBirth: e.target.value }))}
                />
              </div>

              <div className="space-y-1.5 sm:col-span-2">
                <label htmlFor="tenant-address" className="text-sm font-medium text-foreground">Địa chỉ thường trú</label>
                <Input
                  id="tenant-address"
                  value={form.permanentAddress}
                  onChange={(e) =>
                    setForm((prev) => ({ ...prev, permanentAddress: e.target.value }))
                  }
                  placeholder="Phường Đông Hòa, TP. Dĩ An, Bình Dương"
                />
              </div>
            </div>

            <DialogFooter className="gap-2 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setFormOpen(false)}
                className="min-h-[42px]"
              >
                Hủy
              </Button>
              <Button type="submit" disabled={submittingForm} className="min-h-[42px] gap-1.5">
                {submittingForm && <Loader2 className="h-4 w-4 animate-spin" />}
                {editingTenantId ? "Lưu thay đổi" : "Tạo hồ sơ"}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* Dialog Tải ảnh CCCD 2 mặt */}
      <Dialog open={idCardModalOpen} onOpenChange={setIdCardModalOpen}>
        <DialogContent className="sm:max-w-xl max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>Tải ảnh CCCD 2 mặt — {idCardTarget?.fullName}</DialogTitle>
            <DialogDescription>
              Ảnh CCCD được lưu trữ riêng tư an toàn và chỉ xem qua liên kết bảo mật có thời hạn 15 phút. Chấp nhận JPG, PNG, WEBP tối đa 5MB mỗi ảnh.
            </DialogDescription>
          </DialogHeader>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 py-1">
            {/* Mặt trước */}
            <div className="space-y-2">
              <div className="flex items-center justify-between text-xs">
                <span className="font-semibold">CCCD Mặt trước</span>
                {idCardTarget?.hasIdCardFront && (
                  <span className="inline-flex items-center gap-1 text-emerald-600 font-medium">
                    <CheckCircle2 className="h-3.5 w-3.5" /> Đã có ảnh
                  </span>
                )}
              </div>

              <label className="block rounded-xl border border-dashed border-border bg-muted/30 p-3 text-center cursor-pointer hover:border-primary/60 transition-colors">
                <input
                  type="file"
                  accept="image/jpeg,image/png,image/webp"
                  className="hidden"
                  onChange={(e) => {
                    const selected = validateSelectedFile(e.target.files?.[0] ?? null, "mặt trước");
                    e.target.value = "";
                    if (selected) setFrontFile(selected);
                  }}
                />
                {frontPreviewUrl ? (
                  <div className="space-y-2">
                    {/* eslint-disable-next-line @next/next/no-img-element */}
                    <img
                      src={frontPreviewUrl}
                      alt="Xem trước CCCD mặt trước"
                      className="w-full aspect-[16/10] object-cover rounded-lg border border-border"
                    />
                    <span className="text-[11px] text-primary font-medium block truncate">
                      {frontFile?.name}
                    </span>
                  </div>
                ) : (
                  <div className="py-7 space-y-1.5">
                    <Upload className="h-6 w-6 mx-auto text-muted-foreground" />
                    <p className="text-xs font-medium text-foreground">Chọn ảnh mặt trước</p>
                    <p className="text-[11px] text-muted-foreground">JPG, PNG, WEBP &le; 5MB</p>
                  </div>
                )}
              </label>
            </div>

            {/* Mặt sau */}
            <div className="space-y-2">
              <div className="flex items-center justify-between text-xs">
                <span className="font-semibold">CCCD Mặt sau</span>
                {idCardTarget?.hasIdCardBack && (
                  <span className="inline-flex items-center gap-1 text-emerald-600 font-medium">
                    <CheckCircle2 className="h-3.5 w-3.5" /> Đã có ảnh
                  </span>
                )}
              </div>

              <label className="block rounded-xl border border-dashed border-border bg-muted/30 p-3 text-center cursor-pointer hover:border-primary/60 transition-colors">
                <input
                  type="file"
                  accept="image/jpeg,image/png,image/webp"
                  className="hidden"
                  onChange={(e) => {
                    const selected = validateSelectedFile(e.target.files?.[0] ?? null, "mặt sau");
                    e.target.value = "";
                    if (selected) setBackFile(selected);
                  }}
                />
                {backPreviewUrl ? (
                  <div className="space-y-2">
                    {/* eslint-disable-next-line @next/next/no-img-element */}
                    <img
                      src={backPreviewUrl}
                      alt="Xem trước CCCD mặt sau"
                      className="w-full aspect-[16/10] object-cover rounded-lg border border-border"
                    />
                    <span className="text-[11px] text-primary font-medium block truncate">
                      {backFile?.name}
                    </span>
                  </div>
                ) : (
                  <div className="py-7 space-y-1.5">
                    <Upload className="h-6 w-6 mx-auto text-muted-foreground" />
                    <p className="text-xs font-medium text-foreground">Chọn ảnh mặt sau</p>
                    <p className="text-[11px] text-muted-foreground">JPG, PNG, WEBP &le; 5MB</p>
                  </div>
                )}
              </label>
            </div>
          </div>

          <DialogFooter className="gap-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => setIdCardModalOpen(false)}
              className="min-h-[42px]"
            >
              Đóng
            </Button>
            <Button
              type="button"
              disabled={uploadingIdCard || (!frontFile && !backFile)}
              onClick={() => void handleUploadIdCard()}
              className="min-h-[42px] gap-1.5"
            >
              {uploadingIdCard && <Loader2 className="h-4 w-4 animate-spin" />}
              Lưu ảnh CCCD
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* Dialog Cấp tài khoản Khách thuê */}
      <Dialog open={provisionOpen} onOpenChange={setProvisionOpen}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>Cấp tài khoản Cổng cư dân</DialogTitle>
            <DialogDescription>
              Hệ thống sẽ tạo tài khoản cho <strong>{provisionTarget?.fullName}</strong> và gửi liên kết kích hoạt (hiệu lực 24 giờ) tới địa chỉ email bên dưới.
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleProvisionAccount} className="space-y-4">
            <div className="space-y-1.5">
              <label htmlFor="provision-email" className="text-sm font-medium text-foreground">Email nhận liên kết kích hoạt *</label>
              <Input
                id="provision-email"
                type="email"
                required
                value={provisionEmail}
                onChange={(e) => setProvisionEmail(e.target.value)}
                placeholder="khachthue@email.com"
              />
            </div>

            <DialogFooter className="gap-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setProvisionOpen(false)}
                className="min-h-[42px]"
              >
                Hủy
              </Button>
              <Button type="submit" disabled={provisioning} className="min-h-[42px] gap-1.5">
                {provisioning && <Loader2 className="h-4 w-4 animate-spin" />}
                Gửi email kích hoạt
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* Trình xem ảnh CCCD trực tiếp bằng Signed URL */}
      <FilePreviewModal
        open={previewOpen}
        onOpenChange={setPreviewOpen}
        files={previewFiles}
        initialIndex={0}
      />
    </AppShell>
  );
}

export default function TenantsPage() {
  return (
    <RoleGuard allowedRoles={["OWNER", "MANAGER"]}>
      <React.Suspense
        fallback={
          <div className="min-h-screen flex items-center justify-center bg-background">
            <Loader2 className="h-6 w-6 animate-spin text-primary" />
          </div>
        }
      >
        <TenantsContent />
      </React.Suspense>
    </RoleGuard>
  );
}
